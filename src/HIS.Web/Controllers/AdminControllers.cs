using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using HIS.Web.ViewModels;

namespace HIS.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly PasswordHasher<AppUser> _hasher = new();
    public UsersController(HisDbContext db, AuditService audit) { _db = db; _audit = audit; }

    public async Task<IActionResult> Index() => View(await _db.Users.Include(u => u.Department).OrderBy(u => u.Role).ThenBy(u => u.Username).ToListAsync());

    private async Task ListsAsync()
    {
        ViewBag.Departments = (await _db.Departments.OrderBy(d => d.Name).ToListAsync()).Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();
        ViewBag.Roles = AppRoles.All.Select(r => new SelectListItem(AppRoles.DisplayName(r), r)).ToList();
    }

    public async Task<IActionResult> Edit(int id)
    {
        await ListsAsync();
        if (id == 0) return View(new UserFormViewModel());
        var u = await _db.Users.FindAsync(id);
        if (u == null) return NotFound();
        return View(new UserFormViewModel { Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role, Title = u.Title, PractitionerCode = u.PractitionerCode, DepartmentId = u.DepartmentId, Phone = u.Phone, IsActive = u.IsActive });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, UserFormViewModel vm)
    {
        vm.Id = id;
        if (id == 0 && string.IsNullOrWhiteSpace(vm.Password)) ModelState.AddModelError(nameof(vm.Password), L("Nhập mật khẩu cho tài khoản mới"));
        if (!AppRoles.All.Contains(vm.Role)) ModelState.AddModelError(nameof(vm.Role), L("Vai trò không hợp lệ"));
        var username = vm.Username.Trim().ToLower();
        if (await _db.Users.AnyAsync(u => u.Username == username && u.Id != id)) ModelState.AddModelError(nameof(vm.Username), L("Tên đăng nhập đã tồn tại"));
        if (id == User.GetUserId() && (!vm.IsActive || vm.Role != AppRoles.Admin)) ModelState.AddModelError(string.Empty, L("Không tự khóa hoặc hạ quyền tài khoản đang đăng nhập."));
        if (!string.IsNullOrWhiteSpace(vm.Password) && PasswordPolicy.Check(vm.Password, username) is { } weak) ModelState.AddModelError(nameof(vm.Password), weak);
        if (!ModelState.IsValid) { await ListsAsync(); return View(vm); }
        var u = id == 0 ? new AppUser { CreatedAt = DateTime.Now } : await _db.Users.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy người dùng."));
        var self = id == User.GetUserId();
        var reset = !string.IsNullOrWhiteSpace(vm.Password);
        var revoke = vm.ResetTwoFactor || reset || u.Role != vm.Role || u.DepartmentId != vm.DepartmentId || u.IsActive != vm.IsActive || u.Username != username;
        u.Username = username; u.FullName = vm.FullName.Trim(); u.Role = vm.Role; u.Title = vm.Title; u.PractitionerCode = vm.PractitionerCode;
        u.DepartmentId = vm.DepartmentId; u.Phone = vm.Phone; u.IsActive = vm.IsActive;
        if (reset) { u.PasswordHash = _hasher.HashPassword(u, vm.Password!); u.MustChangePassword = !self; }
        // Lưu tài khoản cũng là mở khóa tạm do nhập sai
        u.FailedCount = 0; u.LockedUntil = null;
        // Người dùng mất điện thoại: quản trị gỡ xác thực 2 lớp
        if (vm.ResetTwoFactor) { u.TotpSecret = null; u.TotpLastStep = 0; revoke = true; }
        if (revoke) u.SecurityStamp = Guid.NewGuid().ToString("N");
        if (id == 0) _db.Users.Add(u);
        await _db.SaveChangesAsync();
        if (self && revoke) await StaffCookie.SignInAsync(HttpContext, u, false);
        await _audit.LogAsync(id == 0 ? "Tạo người dùng" : "Sửa người dùng", "AppUser", u.Id, null, $"{u.Username} – {AppRoles.VietnameseName(u.Role)}");
        TempData["Success"] = L("Đã lưu tài khoản {0}.", u.Username);
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Báo cáo thống kê</summary>
[Authorize(Roles = AppRoles.Managers + "," + AppRoles.Cashier + "," + AppRoles.Insurance)]
public class ReportsController : Controller
{
    private readonly HisDbContext _db;
    public ReportsController(HisDbContext db) => _db = db;

    /// <summary>Tổng hợp kế hoạch: bệnh theo ICD-10 và kết quả điều trị của hồ sơ kết thúc trong kỳ (không phải mẫu báo cáo của Bộ Y tế)</summary>
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Planning(DateTime? from, DateTime? to)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        // Cộng dồn trong CSDL: kỳ dài có hàng trăm nghìn hồ sơ, không tải từng hồ sơ về
        var finished = _db.Encounters.Where(e => e.Status != EncounterStatus.Cancelled && e.EndedAt >= f && e.EndedAt < t);
        var groups = await finished
            .GroupBy(e => new { Chapter = e.MainIcd != null ? e.MainIcd.Chapter : null, e.Type, e.Result, e.DischargeType })
            .Select(g => new PlanningGroup(g.Key.Chapter, g.Key.Type, g.Key.Result, g.Key.DischargeType, g.Count()))
            .ToListAsync();
        // Ngày điều trị tính theo Encounter.TreatmentDays nên lấy riêng hai mốc thời gian của hồ sơ nội trú
        var stays = await finished.Where(e => e.Type == EncounterType.Inpatient && e.AdmittedAt != null)
            .Select(e => new { Chapter = e.MainIcd != null ? e.MainIcd.Chapter : null, e.AdmittedAt, e.EndedAt })
            .ToListAsync();
        ViewBag.Days = stays.GroupBy(s => s.Chapter ?? "").ToDictionary(g => g.Key,
            g => g.Sum(s => new Encounter { Type = EncounterType.Inpatient, AdmittedAt = s.AdmittedAt, EndedAt = s.EndedAt }.TreatmentDays));
        return View(groups);
    }

    /// <summary>Biểu 14/BCT: bệnh tật và tử vong tại bệnh viện theo nhóm bệnh ICD-10</summary>
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Bieu14(DateTime? from, DateTime? to, bool all = false)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var encounters = await _db.Encounters.AsNoTracking()
            .Where(e => e.Status != EncounterStatus.Cancelled && e.EndedAt >= f && e.EndedAt < t)
            .Select(e => new { e.Id, Icd = e.MainIcd != null ? e.MainIcd.Code : null, e.Type, e.Patient!.Gender, e.Patient.DateOfBirth, e.EndedAt, e.Result, e.DischargeType })
            .ToListAsync();
        var died = encounters.Where(e => e.Result == TreatmentResult.Died).Select(e => e.Id).ToList();
        var notices = (await _db.ClinicalForms.AsNoTracking().Where(x => x.Type == "TUVONG" && !x.IsCancelled && died.Contains(x.EncounterId)).ToListAsync())
            .ToLookup(x => x.EncounterId);
        var (rows, total, unclassified) = Services.Bieu14.Build(encounters.Select(e =>
        {
            var age = e.EndedAt!.Value.Year - e.DateOfBirth.Year;
            if (e.EndedAt.Value.Date < e.DateOfBirth.Date.AddYears(age)) age--;
            return new Bieu14Case(e.Icd, e.Type == EncounterType.Inpatient, e.Gender == Gender.Female, age, e.Result == TreatmentResult.Died,
                e.DischargeType == DischargeType.Requested && e.Result is TreatmentResult.Worse,
                notices[e.Id].Any(x => ClinicalFormService.Values(x).GetValueOrDefault("onway") == "Có"), notices[e.Id].Any());
        }));
        ViewBag.From = f; ViewBag.To = t.AddDays(-1); ViewBag.All = all;
        ViewBag.Rows = rows; ViewBag.Total = total; ViewBag.Unclassified = unclassified;
        return View();
    }

    /// <summary>Doanh thu viện phí theo nhóm chi phí, khoa, đối tượng (theo ngày quyết toán)</summary>
    public async Task<IActionResult> Revenue(DateTime? from, DateTime? to)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        // Một lần quét, cộng dồn theo mọi chiều cần xem; vài trăm dòng kết quả rồi gộp tiếp ở đây
        var charges = await _db.Charges.Where(c => !c.IsCancelled && c.Encounter!.Status == EncounterStatus.Settled && c.Encounter.SettledAt >= f && c.Encounter.SettledAt < t)
            .GroupBy(c => new { c.XmlGroup, Dept = c.Department != null ? c.Department.Name : null, c.Encounter!.Category, c.Encounter.Type })
            .Select(g => new { g.Key.XmlGroup, g.Key.Dept, g.Key.Category, g.Key.Type, Total = g.Sum(x => x.Amount), Insurance = g.Sum(x => x.InsurancePays), Patient = g.Sum(x => x.PatientCoPay + x.PatientSelfPay) })
            .ToListAsync();
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        List<RevenueRow> Rows<TKey>(Func<int, TKey> key, Func<TKey, string> label) => Enumerable.Range(0, charges.Count).GroupBy(key)
            .Select(g => new RevenueRow(label(g.Key), g.Sum(i => charges[i].Total), g.Sum(i => charges[i].Insurance), g.Sum(i => charges[i].Patient)))
            .OrderByDescending(r => r.Total).ThenBy(r => r.Label).ToList();
        ViewBag.ByGroup = Rows(i => charges[i].XmlGroup, GroupName);
        ViewBag.ByDept = Rows(i => charges[i].Dept, d => d ?? L("(không xác định)"));
        ViewBag.ByCat = Rows(i => (charges[i].Category, charges[i].Type), k => $"{k.Category.GetDisplayName()} – {k.Type.GetDisplayName()}");
        ViewBag.Cash = await _db.Payments.Where(p => !p.IsCancelled && p.PaidAt >= f && p.PaidAt < t)
            .GroupBy(p => p.Kind).Select(g => new { g.Key, Sum = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum);
        return View();
    }

    public static string GroupName(int g) => g switch
    {
        1 => L("Xét nghiệm"), 2 => L("Chẩn đoán hình ảnh"), 3 => L("Thăm dò chức năng"), 4 => L("Thuốc"), 7 => L("Máu"), 8 => L("Thủ thuật, phẫu thuật"),
        10 => L("Vật tư y tế"), 12 => L("Vận chuyển"), 13 => L("Khám bệnh"), 15 => L("Ngày giường"), _ => L("Khác")
    };

    /// <summary>Hoạt động khám chữa bệnh</summary>
    public async Task<IActionResult> Activity(DateTime? from, DateTime? to)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var received = _db.Encounters.Where(e => e.ReceivedAt >= f && e.ReceivedAt < t && e.Status != EncounterStatus.Cancelled);
        var encs = await received
            .GroupBy(e => new { e.Type, e.Category, e.IsEmergency, e.DischargeType, Dept = e.Department!.Name })
            .Select(g => new { g.Key.Type, g.Key.Category, g.Key.IsEmergency, g.Key.DischargeType, g.Key.Dept, Count = g.Count() })
            .ToListAsync();
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        ViewBag.Total = encs.Sum(e => e.Count);
        ViewBag.Outpatient = encs.Where(e => e.Type == EncounterType.Outpatient).Sum(e => e.Count);
        ViewBag.Inpatient = encs.Where(e => e.Type == EncounterType.Inpatient).Sum(e => e.Count);
        ViewBag.Bhyt = encs.Where(e => e.Category == PatientCategory.Bhyt).Sum(e => e.Count);
        ViewBag.Emergency = encs.Where(e => e.IsEmergency).Sum(e => e.Count);
        ViewBag.Transfers = encs.Where(e => e.DischargeType is DischargeType.Transfer or DischargeType.TransferByRequest).Sum(e => e.Count);
        var stays = (await received.Where(e => e.Type == EncounterType.Inpatient && e.AdmittedAt != null && e.EndedAt != null)
            .Select(e => new { e.AdmittedAt, e.EndedAt }).ToListAsync())
            .Select(e => (e.EndedAt!.Value.Date - e.AdmittedAt!.Value.Date).Days + 1).ToList();
        ViewBag.AvgStay = stays.Any() ? stays.Average() : 0;
        ViewBag.ByDept = encs.GroupBy(e => e.Dept).Select(g => (g.Key, g.Sum(x => x.Count))).OrderByDescending(x => x.Item2).ThenBy(x => x.Key).ToList();
        ViewBag.TopIcd = (await received.Where(e => e.MainIcd != null)
                .GroupBy(e => new { e.MainIcd!.Code, e.MainIcd.Name }).Select(g => new { g.Key.Code, g.Key.Name, Count = g.Count() })
                .OrderByDescending(x => x.Count).ThenBy(x => x.Code).Take(15).ToListAsync())
            .Select(x => (x.Code + " – " + x.Name, x.Count)).ToList();
        ViewBag.Cls = (await _db.OrderItems.Where(i => i.Status == OrderItemStatus.Completed && i.ResultAt >= f && i.ResultAt < t)
                .GroupBy(i => i.ServiceItem!.Name).Select(g => new { g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ThenBy(x => x.Key).Take(15).ToListAsync())
            .Select(x => (x.Key, x.Count)).ToList();
        return View();
    }

    /// <summary>Nhật ký truy cập hồ sơ bệnh án & thao tác</summary>
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Audit(DateTime? from, DateTime? to, string? user, [FromQuery(Name = "action")] string? action)
    {
        var f = (from ?? DateTime.Today.AddDays(-7)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var query = _db.AuditLogs.Where(a => a.At >= f && a.At < t);
        if (!string.IsNullOrWhiteSpace(user)) query = query.Where(a => a.Username == user.Trim().ToLower());
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => EF.Functions.ILike(a.Action, Search.Pattern(action)));
        ViewBag.From = f; ViewBag.To = t.AddDays(-1); ViewBag.User = user; ViewBag.Action = action;
        var page = await Grids.Audit.ApplyAsync(query, HttpContext, 50, x => x.OrderByDescending(a => a.Id));
        var pids = page.Items.Where(a => a.PatientId != null).Select(a => a.PatientId!.Value).Distinct().ToList();
        ViewBag.Patients = await _db.Patients.Where(p => pids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.FullName);
        return View(page);
    }
}

public record PlanningGroup(string? Chapter, EncounterType Type, TreatmentResult? Result, DischargeType? DischargeType, int Count);

public record RevenueRow(string Label, decimal Total, decimal Insurance, decimal Patient);
