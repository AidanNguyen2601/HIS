using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

public record ChartPoint(string Label, decimal Value, string Display);
public record ChartData(string Title, string Unit, List<ChartPoint> Points);
public record StatTile(string Label, string Value, string? Note);

public class DashboardModel
{
    public int Days { get; set; }
    public List<StatTile> Tiles { get; set; } = new();
    public ChartData Encounters { get; set; } = null!;
    public ChartData Revenue { get; set; } = null!;
    public ChartData Occupancy { get; set; } = null!;
    public ChartData Diagnoses { get; set; } = null!;
}

[Authorize(Roles = AppRoles.Managers)]
public class DashboardController : Controller
{
    private readonly HisDbContext _db;
    public DashboardController(HisDbContext db) => _db = db;

    public async Task<IActionResult> Index(int days = 30)
    {
        days = days is 7 or 30 or 90 ? days : 30;
        var today = DateTime.Today;
        var from = today.AddDays(1 - days);
        var dates = Enumerable.Range(0, days).Select(i => from.AddDays(i)).ToList();

        var encounters = await _db.Encounters.Where(e => e.ReceivedAt >= from && e.Status != EncounterStatus.Cancelled)
            .Select(e => new { e.ReceivedAt, e.ExamStartedAt, e.MainIcdId }).ToListAsync();
        var payments = await _db.Payments.Where(p => p.PaidAt >= from && !p.IsCancelled).Select(p => new { p.PaidAt, p.Kind, p.Amount }).ToListAsync();
        var perDay = encounters.GroupBy(e => e.ReceivedAt.Date).ToDictionary(g => g.Key, g => g.Count());
        var money = payments.GroupBy(p => p.PaidAt.Date).ToDictionary(g => g.Key, g => g.Sum(p => p.Kind == PaymentKind.Refund ? -p.Amount : p.Amount));

        var beds = await _db.Beds.Where(b => b.IsActive).Select(b => new { b.Id, Department = b.Room!.Department!.Name }).ToListAsync();
        var occupied = (await _db.BedAssignments.Where(a => a.ToAt == null && a.Encounter!.Status == EncounterStatus.Admitted).Select(a => a.BedId).ToListAsync()).ToHashSet();
        var occupancy = beds.GroupBy(b => b.Department).OrderBy(g => g.Key).Select(g =>
        {
            var used = g.Count(b => occupied.Contains(b.Id));
            var pct = Math.Round(100m * used / g.Count(), 0);
            return new ChartPoint(g.Key, pct, $"{pct:0}% ({used}/{g.Count()})");
        }).ToList();

        var icdIds = encounters.Where(e => e.MainIcdId != null).GroupBy(e => e.MainIcdId!.Value).OrderByDescending(g => g.Count()).Take(10)
            .Select(g => (Id: g.Key, Count: g.Count())).ToList();
        var ids = icdIds.Select(x => x.Id).ToList();
        var icds = await _db.Icds.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id);

        var waits = encounters.Where(e => e.ExamStartedAt > e.ReceivedAt).Select(e => (e.ExamStartedAt!.Value - e.ReceivedAt).TotalMinutes).ToList();
        var labs = await _db.OrderItems.Where(i => i.ServiceItem!.Group == ServiceGroup.Lab && i.Status == OrderItemStatus.Completed && i.ResultAt >= from)
            .Select(i => new { i.ServiceOrder!.OrderedAt, i.ResultAt }).ToListAsync();
        var turnaround = labs.Select(x => (x.ResultAt!.Value - x.OrderedAt).TotalMinutes).Where(m => m >= 0).ToList();

        var totalBeds = beds.Count;
        var usedBeds = beds.Count(b => occupied.Contains(b.Id));
        return View(new DashboardModel
        {
            Days = days,
            Tiles = new()
            {
                new(L("Lượt khám hôm nay"), perDay.GetValueOrDefault(today).ToString("N0"), L("{0:N0} lượt trong {1} ngày", encounters.Count, days)),
                new(L("Thực thu hôm nay"), money.GetValueOrDefault(today).ToMoney() + " " + L("đ"), L("{0} đ trong {1} ngày", money.Values.Sum().ToMoney(), days)),
                new(L("Công suất giường"), totalBeds == 0 ? "–" : $"{100.0 * usedBeds / totalBeds:0}%", L("{0}/{1} giường", usedBeds, totalBeds)),
                new(L("Chờ khám (trung vị)"), Minutes(waits), L("Từ tiếp đón đến bắt đầu khám")),
                new(L("Trả xét nghiệm (trung vị)"), Minutes(turnaround), L("Từ chỉ định đến có kết quả")),
            },
            Encounters = new(L("Lượt tiếp đón theo ngày"), L("lượt"), dates.Select(d => new ChartPoint(d.ToString("dd/MM"), perDay.GetValueOrDefault(d), perDay.GetValueOrDefault(d).ToString("N0"))).ToList()),
            Revenue = new(L("Thực thu theo ngày (thu − hoàn)"), L("đ"), dates.Select(d => new ChartPoint(d.ToString("dd/MM"), money.GetValueOrDefault(d), money.GetValueOrDefault(d).ToMoney())).ToList()),
            Occupancy = new(L("Công suất giường hiện tại theo khoa"), "%", occupancy),
            Diagnoses = new(L("Bệnh chính thường gặp ({0} ngày)", days), L("lượt"), icdIds.Select(x => new ChartPoint($"{icds[x.Id].Code} {icds[x.Id].Name}", x.Count, x.Count.ToString("N0"))).ToList()),
        });
    }

    private static string Minutes(List<double> values)
    {
        if (values.Count == 0) return "–";
        values.Sort();
        var median = (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
        return median < 90 ? L("{0:0} phút", median) : L("{0:0.#} giờ", median / 60);
    }
}

/// <summary>Nháp tóm tắt bệnh án bằng AI: xem trước dữ liệu sẽ gửi, rồi mới gửi</summary>
[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor)]
public class AiController : Controller
{
    private readonly HisDbContext _db;
    private readonly AiSummaryService _ai;
    private readonly AuditService _audit;
    public AiController(HisDbContext db, AiSummaryService ai, AuditService audit) { _db = db; _ai = ai; _audit = audit; }

    private async Task<Encounter> GetAsync(int id)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (!await _ai.HasConsentAsync(enc.PatientId))
            throw new BusinessException(L("Người bệnh chưa đồng ý xử lý dữ liệu cá nhân (ghi nhận tại trang bệnh nhân)."));
        return enc;
    }

    public async Task<IActionResult> Summary(int id)
    {
        if (!_ai.Enabled) return NotFound();
        var enc = await GetAsync(id);
        ViewBag.Input = await _ai.BuildInputAsync(enc);
        return View(enc);
    }

    // Không lưu bản nháp vào CSDL: bác sĩ đọc, sửa và tự chép vào bệnh án
    [HttpPost]
    public async Task<IActionResult> Summary(int id, CancellationToken ct)
    {
        if (!_ai.Enabled) return NotFound();
        var enc = await GetAsync(id);
        var input = await _ai.BuildInputAsync(enc);
        ViewBag.Input = input;
        ViewBag.Draft = await _ai.DraftAsync(input, ct);
        await _audit.LogAsync("Gửi dữ liệu cho AI", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} – {input.Length} ký tự");
        return View(enc);
    }
}
