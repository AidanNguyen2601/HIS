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
        return View(await _db.Encounters.Include(e => e.MainIcd).Include(e => e.Department)
            .Where(e => e.Status != EncounterStatus.Cancelled && e.EndedAt >= f && e.EndedAt < t).AsNoTracking().ToListAsync());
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
        var charges = await _db.Charges.Where(c => !c.IsCancelled && c.Encounter!.Status == EncounterStatus.Settled && c.Encounter.SettledAt >= f && c.Encounter.SettledAt < t)
            .Select(c => new { c.XmlGroup, Dept = c.Department != null ? c.Department.Name : L("(không xác định)"), c.Amount, c.InsurancePays, c.PatientCoPay, c.PatientSelfPay, Cat = c.Encounter!.Category, Type = c.Encounter.Type })
            .ToListAsync();
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        ViewBag.ByGroup = charges.GroupBy(c => c.XmlGroup).Select(g => new RevenueRow(GroupName(g.Key), g.Sum(x => x.Amount), g.Sum(x => x.InsurancePays), g.Sum(x => x.PatientCoPay + x.PatientSelfPay))).OrderByDescending(r => r.Total).ToList();
        ViewBag.ByDept = charges.GroupBy(c => c.Dept).Select(g => new RevenueRow(g.Key, g.Sum(x => x.Amount), g.Sum(x => x.InsurancePays), g.Sum(x => x.PatientCoPay + x.PatientSelfPay))).OrderByDescending(r => r.Total).ToList();
        ViewBag.ByCat = charges.GroupBy(c => (c.Cat, c.Type)).Select(g => new RevenueRow($"{g.Key.Cat.GetDisplayName()} – {g.Key.Type.GetDisplayName()}", g.Sum(x => x.Amount), g.Sum(x => x.InsurancePays), g.Sum(x => x.PatientCoPay + x.PatientSelfPay))).OrderByDescending(r => r.Total).ToList();
        var pays = await _db.Payments.Where(p => !p.IsCancelled && p.PaidAt >= f && p.PaidAt < t).Select(p => new { p.Kind, p.Method, p.Amount }).ToListAsync();
        ViewBag.Cash = pays.GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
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
        var encs = await _db.Encounters.Where(e => e.ReceivedAt >= f && e.ReceivedAt < t && e.Status != EncounterStatus.Cancelled)
            .Select(e => new { e.Type, e.Category, e.IsEmergency, e.Result, e.DischargeType, Dept = e.Department!.Name, Icd = e.MainIcd != null ? e.MainIcd.Code + " – " + e.MainIcd.Name : null, e.AdmittedAt, e.EndedAt })
            .ToListAsync();
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        ViewBag.Total = encs.Count;
        ViewBag.Outpatient = encs.Count(e => e.Type == EncounterType.Outpatient);
        ViewBag.Inpatient = encs.Count(e => e.Type == EncounterType.Inpatient);
        ViewBag.Bhyt = encs.Count(e => e.Category == PatientCategory.Bhyt);
        ViewBag.Emergency = encs.Count(e => e.IsEmergency);
        ViewBag.Transfers = encs.Count(e => e.DischargeType is DischargeType.Transfer or DischargeType.TransferByRequest);
        var stays = encs.Where(e => e.Type == EncounterType.Inpatient && e.AdmittedAt != null && e.EndedAt != null).Select(e => (e.EndedAt!.Value.Date - e.AdmittedAt!.Value.Date).Days + 1).ToList();
        ViewBag.AvgStay = stays.Any() ? stays.Average() : 0;
        ViewBag.ByDept = encs.GroupBy(e => e.Dept).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ToList();
        ViewBag.TopIcd = encs.Where(e => e.Icd != null).GroupBy(e => e.Icd!).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).Take(15).ToList();
        ViewBag.Cls = (await _db.OrderItems.Where(i => i.Status == OrderItemStatus.Completed && i.ResultAt >= f && i.ResultAt < t).Select(i => i.ServiceItem!.Name).ToListAsync())
            .GroupBy(x => x).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).Take(15).ToList();
        return View();
    }

    /// <summary>Nhật ký truy cập hồ sơ bệnh án & thao tác</summary>
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Audit([FromServices] PreferenceService prefs, DateTime? from, DateTime? to, string? user, [FromQuery(Name = "action")] string? action, int page = 1)
    {
        var f = (from ?? DateTime.Today.AddDays(-7)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var query = _db.AuditLogs.Where(a => a.At >= f && a.At < t);
        if (!string.IsNullOrWhiteSpace(user)) query = query.Where(a => a.Username == user.Trim().ToLower());
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => EF.Functions.ILike(a.Action, Search.Pattern(action)));
        var total = await query.CountAsync(); page = Math.Max(1, page);
        ViewBag.From = f; ViewBag.To = t.AddDays(-1); ViewBag.User = user; ViewBag.Action = action;
        var size = await prefs.PageSizeAsync(User.GetUserId(), "audit", 50);
        var items = await query.OrderByDescending(a => a.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        var pids = items.Where(a => a.PatientId != null).Select(a => a.PatientId!.Value).Distinct().ToList();
        ViewBag.Patients = await _db.Patients.Where(p => pids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.FullName);
        return View(new PagedList<AuditLog>(items, total, page, size));
    }
}

public record RevenueRow(string Label, decimal Total, decimal Insurance, decimal Patient);
