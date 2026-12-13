using static HIS.Web.Infrastructure.Lang;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

public static class PortalAuth
{
    public const string Scheme = "Portal";
    // Cố ý không dùng NameIdentifier: người bệnh không bao giờ được coi là người dùng nội bộ
    public const string AccountClaim = "portal:account";
    public const string StampClaim = "portal:stamp";
    public const string RateLimit = "portal-login";

    public static ClaimsPrincipal Principal(PortalAccount a) => new(new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.Name, "portal:" + a.Patient!.Code),
        new Claim(AccountClaim, a.Id.ToString()),
        new Claim(StampClaim, a.SecurityStamp),
    }, Scheme));
}

/// <summary>Cổng người bệnh bị tắt (mặc định) thì mọi địa chỉ /Portal trả 404</summary>
public class PortalEnabledFilter : IResourceFilter
{
    private readonly HisSettings _cfg;
    public PortalEnabledFilter(IOptions<HisSettings> cfg) => _cfg = cfg.Value;
    public void OnResourceExecuting(ResourceExecutingContext context) { if (!_cfg.PortalEnabled) context.Result = new NotFoundResult(); }
    public void OnResourceExecuted(ResourceExecutedContext context) { }
}

public record PortalVisit(Encounter Encounter, List<ServiceOrderItem> Results, List<PrescriptionItem> Medicines);

/// <summary>Người bệnh chỉ xem dữ liệu của chính mình: lượt khám đã kết thúc, kết quả đã duyệt, lịch hẹn</summary>
[Authorize(AuthenticationSchemes = PortalAuth.Scheme), ServiceFilter(typeof(PortalEnabledFilter))]
public class PortalController : Controller
{
    private static readonly EncounterStatus[] Finished = { EncounterStatus.ExamDone, EncounterStatus.Discharged, EncounterStatus.Settled };
    private readonly HisDbContext _db;
    private readonly PortalService _portal;
    private readonly AppointmentService _appointments;
    private readonly AuditService _audit;
    public PortalController(HisDbContext db, PortalService portal, AppointmentService appointments, AuditService audit)
    { _db = db; _portal = portal; _appointments = appointments; _audit = audit; }

    /// <summary>Kiểm tra tài khoản ở mỗi lần gọi: bị khóa hoặc cấp lại mã thì phiên cũ hết hiệu lực</summary>
    private async Task<Patient?> MeAsync()
    {
        int.TryParse(User.FindFirstValue(PortalAuth.AccountClaim), out var id);
        var stamp = User.FindFirstValue(PortalAuth.StampClaim);
        return await _db.PortalAccounts.Where(a => a.Id == id && a.IsActive && a.SecurityStamp == stamp).Select(a => a.Patient).FirstOrDefaultAsync();
    }

    private async Task<IActionResult> SignOutToLoginAsync()
    {
        await HttpContext.SignOutAsync(PortalAuth.Scheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult Login() => View();

    [HttpPost, AllowAnonymous, EnableRateLimiting(PortalAuth.RateLimit)]
    public async Task<IActionResult> Login(string? patientCode, string? password)
    {
        var a = await _portal.LoginAsync(patientCode, password);
        if (a == null)
        {
            ViewBag.Error = L("Thông tin đăng nhập không đúng hoặc tài khoản đang bị khóa. Sai {0} lần sẽ khóa {1} phút.", PortalService.MaxFailures, PortalService.LockMinutes);
            return View();
        }
        await HttpContext.SignInAsync(PortalAuth.Scheme, PortalAuth.Principal(a));
        await _audit.LogAsync("Người bệnh đăng nhập cổng", "Patient", a.PatientId, a.PatientId, a.Patient!.Code);
        return RedirectToAction(nameof(Index));
    }

    [AllowAnonymous]
    public IActionResult Activate() => View();

    [HttpPost, AllowAnonymous, EnableRateLimiting(PortalAuth.RateLimit)]
    public async Task<IActionResult> Activate(string? patientCode, DateTime? dateOfBirth, string? activationCode, string? password, string? confirm)
    {
        if (password == null || password.Length < 8 || password != confirm)
        {
            ViewBag.Error = L("Mật khẩu tối thiểu 8 ký tự và hai lần nhập phải giống nhau.");
            return View();
        }
        var a = await _portal.ActivateAsync(patientCode, dateOfBirth, activationCode, password);
        if (a == null)
        {
            ViewBag.Error = L("Thông tin không đúng, mã đã hết hạn hoặc tài khoản đang bị khóa. Liên hệ quầy tiếp đón để cấp lại mã.");
            return View();
        }
        await HttpContext.SignInAsync(PortalAuth.Scheme, PortalAuth.Principal(a));
        await _audit.LogAsync("Người bệnh kích hoạt cổng", "Patient", a.PatientId, a.PatientId, a.Patient!.Code);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Logout() => await SignOutToLoginAsync();

    public async Task<IActionResult> Index()
    {
        var me = await MeAsync();
        if (me == null) return await SignOutToLoginAsync();
        ViewBag.Patient = me;
        return View(await _db.Encounters.Include(e => e.Department).Include(e => e.MainIcd)
            .Where(e => e.PatientId == me.Id && Finished.Contains(e.Status)).OrderByDescending(e => e.ReceivedAt).Take(50).ToListAsync());
    }

    public async Task<IActionResult> Visit(int id)
    {
        var me = await MeAsync();
        if (me == null) return await SignOutToLoginAsync();
        var enc = await _db.Encounters.Include(e => e.Department).Include(e => e.MainIcd).Include(e => e.Doctor)
            .FirstOrDefaultAsync(e => e.Id == id && e.PatientId == me.Id && Finished.Contains(e.Status));
        if (enc == null) return NotFound();
        var results = await _db.OrderItems.Include(i => i.ServiceItem).Include(i => i.Results).ThenInclude(r => r.LabParameter)
            .Where(i => i.ServiceOrder!.EncounterId == id && i.Status == OrderItemStatus.Completed && i.ApprovedById != null)
            .OrderBy(i => i.ResultAt).AsSplitQuery().ToListAsync();
        var medicines = await _db.PrescriptionItems.Include(i => i.Drug)
            .Where(i => i.Prescription!.EncounterId == id && i.Prescription.Status != PrescriptionStatus.Cancelled).OrderBy(i => i.Id).ToListAsync();
        await _audit.LogAsync("Người bệnh xem lượt khám", "Encounter", id, me.Id, enc.Number);
        ViewBag.Patient = me;
        return View(new PortalVisit(enc, results, medicines));
    }

    public async Task<IActionResult> Appointments()
    {
        var me = await MeAsync();
        if (me == null) return await SignOutToLoginAsync();
        ViewBag.Patient = me;
        ViewBag.Rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        return View(await _db.Appointments.Include(a => a.Room).Where(a => a.PatientId == me.Id).OrderByDescending(a => a.ScheduledAt).Take(30).ToListAsync());
    }

    // Trang cổng không dùng BusinessExceptionFilter (chuyển hướng theo Referer), bắt lỗi ngay tại đây
    [HttpPost]
    public async Task<IActionResult> Book(int roomId, DateTime scheduledAt, string? phone, string? reason)
    {
        var me = await MeAsync();
        if (me == null) return await SignOutToLoginAsync();
        try
        {
            if (scheduledAt > DateTime.Now.AddDays(60)) throw new BusinessException(L("Chỉ đặt lịch trong 60 ngày tới."));
            await _db.LockAsync($"portal:{me.Id}");
            if (await _db.Appointments.CountAsync(a => a.PatientId == me.Id && a.Status == AppointmentStatus.Booked && a.ScheduledAt >= DateTime.Today) >= 3)
                throw new BusinessException(L("Bạn đang có 3 lịch hẹn chờ khám."));
            var a = await _appointments.BookAsync(me.Id, null, phone, roomId, scheduledAt, reason?.Trim());
            TempData["Success"] = L("Đã đặt lịch {0} lúc {1}.", a.Number, a.ScheduledAt.ToDateTime());
        }
        catch (BusinessException ex) { this.Rollback(_db); TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Appointments));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var me = await MeAsync();
        if (me == null) return await SignOutToLoginAsync();
        if (!await _db.Appointments.AnyAsync(a => a.Id == id && a.PatientId == me.Id)) return NotFound();
        try { await _appointments.CancelAsync(id, "Người bệnh hủy trên cổng"); TempData["Success"] = L("Đã hủy lịch hẹn."); }
        catch (BusinessException ex) { this.Rollback(_db); TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Appointments));
    }
}

/// <summary>Nhân viên tiếp đón cấp mã / khóa tài khoản cổng từ trang bệnh nhân</summary>
[Authorize(Roles = PortalAccountController.Issuers), ServiceFilter(typeof(PortalEnabledFilter))]
public class PortalAccountController : Controller
{
    /// <summary>Cấp thông tin đăng nhập là việc tại quầy: không gồm bác sĩ, điều dưỡng</summary>
    public const string Issuers = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Receptionist;
    private readonly PortalService _portal;
    public PortalAccountController(PortalService portal) => _portal = portal;

    [HttpPost]
    public async Task<IActionResult> Issue(int id)
    {
        var code = await _portal.IssueCodeAsync(id);
        TempData["PortalCode"] = code;
        return RedirectToAction("Details", "Patients", new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, bool active)
    {
        await _portal.SetActiveAsync(id, active);
        TempData["Success"] = active ? L("Đã mở tài khoản.") : L("Đã khóa tài khoản.");
        return RedirectToAction("Details", "Patients", new { id });
    }
}
