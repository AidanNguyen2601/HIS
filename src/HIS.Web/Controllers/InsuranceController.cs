using static HIS.Web.Infrastructure.Lang;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Giám định BHYT: danh sách hồ sơ đã quyết toán, tạo lô XML 130 gửi cổng giám định</summary>
[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Insurance)]
public class InsuranceController : Controller
{
    private readonly HisDbContext _db;
    private readonly BhytXmlService _xml;
    public InsuranceController(HisDbContext db, BhytXmlService xml) { _db = db; _xml = xml; }

    public async Task<IActionResult> Index(int? year, int? month)
    {
        var y = year ?? DateTime.Today.Year; var m = month ?? DateTime.Today.Month;
        var from = new DateTime(y, m, 1); var to = from.AddMonths(1);
        ViewBag.Year = y; ViewBag.Month = m;
        var records = _db.Encounters.Include(e => e.Patient).Include(e => e.MainIcd).Include(e => e.BhytBatch)
            .Where(e => e.Category == PatientCategory.Bhyt && e.Status == EncounterStatus.Settled && e.SettledAt >= from && e.SettledAt < to);
        // Số hồ sơ chưa gửi tính trên cả tháng (nút "Tạo lô"), dòng cộng tính trên các hồ sơ khớp bộ lọc cột
        ViewBag.Count = await records.CountAsync();
        ViewBag.Pending = await records.CountAsync(e => e.BhytBatchId == null);
        var grid = Grids.InsuranceRecords;
        var filtered = grid.Filter(records, Request);
        ViewBag.TotalCost = await filtered.SumAsync(e => e.TotalCost);
        ViewBag.InsurancePays = await filtered.SumAsync(e => e.InsurancePays);
        ViewBag.Records = (await grid.PageAsync(filtered, HttpContext, 50, x => x.OrderBy(e => e.SettledAt))).Items.ToList();
        ViewBag.Issues = await _xml.ValidateAsync(y, m);
        return View(await _db.BhytBatches.Include(b => b.CreatedBy).OrderByDescending(b => b.CreatedAt).Take(50).ToListAsync());
    }

    /// <summary>Sổ theo dõi xuất toán sau giám định</summary>
    public async Task<IActionResult> Rejections() =>
        View((await Grids.Rejections.ApplyAsync(_db.BhytRejections.Include(r => r.Encounter).ThenInclude(e => e!.Patient).Include(r => r.RecordedBy),
            HttpContext, 50, x => x.OrderByDescending(r => r.RecordedAt))).Items.ToList());

    [HttpPost]
    public async Task<IActionResult> AddRejection(string? number, decimal amount, string? reason)
    {
        var enc = await _db.Encounters.FirstOrDefaultAsync(e => e.Number == (number ?? "").Trim()) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (enc.BhytBatchId == null) throw new BusinessException(L("Hồ sơ chưa nằm trong lô gửi giám định."));
        if (amount <= 0 || amount > enc.InsurancePays) throw new BusinessException(L("Số tiền xuất toán phải lớn hơn 0 và không vượt số BHYT thanh toán."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do xuất toán."));
        _db.BhytRejections.Add(new BhytRejection { EncounterId = enc.Id, Amount = amount, Reason = reason.Trim(), RecordedById = User.GetUserId() });
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã ghi khoản xuất toán.");
        return RedirectToAction(nameof(Rejections));
    }

    [HttpPost]
    public async Task<IActionResult> ResolveRejection(int id, RejectionStatus status, string? response)
    {
        var r = await _db.BhytRejections.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        if (!Enum.IsDefined(status)) throw new BusinessException(L("Trạng thái không hợp lệ."));
        r.Status = status; r.Response = response?.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã cập nhật khoản xuất toán.");
        return RedirectToAction(nameof(Rejections));
    }

    [HttpPost]
    public async Task<IActionResult> Create(int year, int month)
    {
        var b = await _xml.CreateBatchAsync(year, month);
        TempData["Success"] = L("Đã tạo lô {0}: {1} hồ sơ, BHYT thanh toán {2:N0} đ.", b.Number, b.RecordCount, b.TotalInsurance);
        return RedirectToAction(nameof(Batch), new { id = b.Id });
    }

    public async Task<IActionResult> Batch(int id)
    {
        var b = await _db.BhytBatches.Include(x => x.CreatedBy).FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound();
        ViewBag.Files = BhytXmlService.Decode(b.Xml);
        ViewBag.Records = await _db.Encounters.Include(e => e.Patient).Where(e => e.BhytBatchId == id).OrderBy(e => e.Number).ToListAsync();
        return View(b);
    }

    public async Task<IActionResult> Download(int id)
    {
        var b = await _db.BhytBatches.FindAsync(id);
        return b == null ? NotFound() : File(Encoding.UTF8.GetBytes(b.Xml), "application/xml", b.FileName);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var b = await _db.BhytBatches.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy lô."));
        await _xml.DeleteBatchAsync(b);
        TempData["Success"] = L("Đã gỡ lô {0} – hồ sơ trở về trạng thái chưa gửi.", b.Number);
        return RedirectToAction(nameof(Index), new { year = b.Year, month = b.Month });
    }
}
