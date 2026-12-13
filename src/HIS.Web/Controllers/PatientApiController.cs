using static HIS.Web.Infrastructure.Lang;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

public record LoginRequest(string? PatientCode, string? Password);
public record ActivateRequest(string? PatientCode, DateTime? DateOfBirth, string? ActivationCode, string? Password);
public record CheckoutRequest(string? Coverage, string? CardNo, string? Insurer, string? PolicyNo);
public record PasswordRequest(string? CurrentPassword, string? NewPassword);
public record BookRequest(int RoomId, DateTime ScheduledAt, string? Phone, string? Reason, int? DoctorId = null);
public record GuestBookRequest(string? FullName, string? Phone, int RoomId, DateTime ScheduledAt, string? Reason, int? DoctorId = null);

/// <summary>
/// API của ứng dụng di động cho người bệnh (thư mục mobile/). Cùng quy tắc với cổng /Portal:
/// chỉ dữ liệu của chính mình, kết quả đã duyệt của lượt khám đã kết thúc. Tắt cổng người bệnh thì trả 404.
/// </summary>
[ApiController, Route("api/patient"), IgnoreAntiforgeryToken]
[Authorize(AuthenticationSchemes = PatientTokenHandler.Scheme_), ServiceFilter(typeof(PortalEnabledFilter))]
public class PatientApiController : Controller
{
    private static readonly EncounterStatus[] Finished = { EncounterStatus.ExamDone, EncounterStatus.Discharged, EncounterStatus.Settled };
    private readonly HisDbContext _db;
    private readonly PortalService _portal;
    private readonly PatientTokens _tokens;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    private readonly AppointmentService _appointments;
    public PatientApiController(HisDbContext db, PortalService portal, PatientTokens tokens, AuditService audit, IOptions<HisSettings> cfg,
        AppointmentService appointments)
    { _db = db; _portal = portal; _tokens = tokens; _audit = audit; _cfg = cfg.Value; _appointments = appointments; }

    private int PatientId => int.Parse(User.FindFirstValue(PatientTokenHandler.PatientClaim)!);
    private int AccountId => int.Parse(User.FindFirstValue(PortalAuth.AccountClaim)!);

    private ObjectResult Error(int status, string message) => StatusCode(status, new { error = message });

    private object Session(PortalAccount a)
    {
        var (token, expiresAt) = _tokens.Issue(a);
        return new { token, expiresAt, patientCode = a.Patient!.Code, fullName = a.Patient.FullName };
    }

    // ---------------- Không cần đăng nhập

    [HttpGet("config"), AllowAnonymous]
    public IActionResult Config() => Ok(new
    {
        hospitalName = _cfg.HospitalName, address = _cfg.Address, phone = _cfg.Phone,
        guestBooking = _cfg.OnlineBookingEnabled, queueTickets = _cfg.KioskEnabled,
        bookingDays = PortalService.BookingDaysAhead, guestBookingDays = BookingController.MaxDaysAhead,
    });

    [HttpGet("rooms"), AllowAnonymous]
    public async Task<IActionResult> Rooms() => Ok(await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code)
        .Select(r => new { r.Id, r.Name, department = r.Department!.Name }).ToListAsync());

    [HttpGet("specialties"), AllowAnonymous]
    public async Task<IActionResult> Specialties() => Ok(await _appointments.SpecialtiesAsync());

    /// <summary>Bác sĩ theo chuyên khoa hoặc theo phòng, kèm ảnh và các ngày còn nhận lịch</summary>
    [HttpGet("doctors"), AllowAnonymous]
    public async Task<IActionResult> Doctors(int? roomId, int? specialtyId) =>
        Ok(await _appointments.DoctorsAsync(roomId, PortalService.BookingDaysAhead, specialtyId));

    [HttpGet("slots"), AllowAnonymous]
    public async Task<IActionResult> Slots(int doctorId, int? roomId, DateTime date) =>
        Ok((await _appointments.SlotsAsync(doctorId, date)).Where(s => roomId == null || s.RoomId == roomId)
            .Select(s => new { s.At, s.Left, s.RoomId, s.Room }));

    // Bước sau khi đặt: ai giữ mã thanh toán của lịch thì làm được, kể cả khách chưa có tài khoản
    [HttpGet("checkout/{token}"), AllowAnonymous]
    public async Task<IActionResult> Checkout(string token, [FromServices] CheckoutService checkout) =>
        await checkout.GetAsync(token) is { } info ? Ok(info) : NotFound();

    [HttpPost("checkout/{token}"), AllowAnonymous, EnableRateLimiting(PublicPages.RateLimit)]
    public async Task<IActionResult> Checkout(string token, CheckoutRequest request, [FromServices] CheckoutService checkout)
    {
        try
        {
            var (amount, payUrl) = await checkout.ChooseAsync(token, request.Coverage, request.CardNo, request.Insurer, request.PolicyNo,
                $"{Request.Scheme}://{Request.Host}{Request.PathBase}", HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1");
            return Ok(new { amount, payUrl });
        }
        catch (BusinessException ex) { this.Rollback(_db); return Error(400, ex.Message); }
    }

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(PortalAuth.RateLimit)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var a = await _portal.LoginAsync(request.PatientCode, request.Password);
        if (a == null) return Error(401, L("Thông tin đăng nhập không đúng hoặc tài khoản đang bị khóa. Sai {0} lần sẽ khóa {1} phút.", PortalService.MaxFailures, PortalService.LockMinutes));
        await _audit.LogAsync("Người bệnh đăng nhập ứng dụng", "Patient", a.PatientId, a.PatientId, a.Patient!.Code);
        return Ok(Session(a));
    }

    [HttpPost("activate"), AllowAnonymous, EnableRateLimiting(PortalAuth.RateLimit)]
    public async Task<IActionResult> Activate(ActivateRequest request)
    {
        if (request.Password is not { Length: >= 8 }) return Error(400, L("Mật khẩu tối thiểu 8 ký tự."));
        var a = await _portal.ActivateAsync(request.PatientCode, request.DateOfBirth, request.ActivationCode, request.Password);
        if (a == null) return Error(401, L("Thông tin không đúng, mã đã hết hạn hoặc tài khoản đang bị khóa. Liên hệ quầy tiếp đón để cấp lại mã."));
        await _audit.LogAsync("Người bệnh kích hoạt cổng", "Patient", a.PatientId, a.PatientId, a.Patient!.Code);
        return Ok(Session(a));
    }

    [HttpPost("guest-booking"), AllowAnonymous, EnableRateLimiting(PublicPages.RateLimit)]
    public async Task<IActionResult> GuestBooking(GuestBookRequest request)
    {
        if (!_cfg.OnlineBookingEnabled) return NotFound();
        try
        {
            var a = await _portal.GuestBookAsync(request.FullName, request.Phone, request.RoomId, request.ScheduledAt, request.Reason, request.DoctorId);
            return Ok(new { a.Number, a.ScheduledAt, a.PayToken });
        }
        catch (BusinessException ex) { this.Rollback(_db); return Error(400, ex.Message); }
    }

    // ---------------- Tài khoản

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var p = await _db.Patients.AsNoTracking().FirstAsync(x => x.Id == PatientId);
        return Ok(new
        {
            p.Code, p.FullName, p.DateOfBirth, gender = p.Gender.GetDisplayName(), p.Phone, p.Address, p.Allergies,
            bloodGroup = p.BloodGroup?.GetDisplayName(),
            insurance = p.InsuranceCardNo == null ? null : new { cardNo = p.InsuranceCardNo, facility = p.InsuranceFacility, from = p.InsuranceFrom, to = p.InsuranceTo },
        });
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(PasswordRequest request)
    {
        if (request.NewPassword is not { Length: >= 8 }) return Error(400, L("Mật khẩu tối thiểu 8 ký tự."));
        var a = await _portal.ChangePasswordAsync(AccountId, request.CurrentPassword, request.NewPassword);
        if (a == null) return Error(400, L("Mật khẩu hiện tại không đúng."));
        await _audit.LogAsync("Người bệnh đổi mật khẩu", "Patient", a.PatientId, a.PatientId, a.Patient!.Code);
        return Ok(Session(a));
    }

    /// <summary>Đăng xuất trên mọi thiết bị: đổi dấu bảo mật nên token cũ hết hiệu lực</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await _portal.EndSessionsAsync(AccountId);
        return NoContent();
    }

    // ---------------- Trang chủ

    [HttpGet("home")]
    public async Task<IActionResult> Home()
    {
        var me = PatientId;
        var today = DateTime.Today;
        var upcoming = await _db.Appointments.AsNoTracking()
            .Where(a => a.PatientId == me && a.Status == AppointmentStatus.Booked && a.ScheduledAt >= today)
            .OrderBy(a => a.ScheduledAt).Take(3).Select(a => new { a.Id, a.Number, a.ScheduledAt, room = a.Room!.Name, doctor = a.Doctor!.FullName }).ToListAsync();

        var queues = new List<object>();
        var waiting = await _db.Encounters.AsNoTracking()
            .Where(e => e.PatientId == me && e.ReceivedAt >= today && e.Status == EncounterStatus.Waiting && e.ExamRoomId != null)
            .Select(e => new { e.Id, e.QueueNo, e.IsEmergency, RoomId = e.ExamRoomId!.Value, Room = e.ExamRoom!.Name }).ToListAsync();
        foreach (var w in waiting)
        {
            var current = await _db.QueueCalls.Where(c => c.RoomId == w.RoomId && c.CalledAt >= today).OrderByDescending(c => c.Id)
                .Select(c => (int?)c.Encounter!.QueueNo).FirstOrDefaultAsync();
            var ahead = await _db.Encounters.CountAsync(e => e.ExamRoomId == w.RoomId && e.ReceivedAt >= today && e.Status == EncounterStatus.Waiting
                && e.Id != w.Id && !_db.QueueCalls.Any(c => c.EncounterId == e.Id && c.CalledAt >= today)
                && ((e.IsEmergency && !w.IsEmergency) || (e.IsEmergency == w.IsEmergency && e.QueueNo < w.QueueNo)));
            var called = await _db.QueueCalls.AnyAsync(c => c.EncounterId == w.Id && c.CalledAt >= today);
            queues.Add(new { room = w.Room, number = w.QueueNo, current, ahead = called ? 0 : ahead, called });
        }

        var ticket = await _db.QueueTickets.AsNoTracking().Where(t => t.Date == today && t.Appointment!.PatientId == me)
            .Select(t => new { t.Number, t.CalledAt, t.Counter }).FirstOrDefaultAsync();

        var due = (await OpenBillsAsync()).Sum(b => Math.Max(0, b.Totals.Due));
        return Ok(new { upcoming, queues, ticket, due });
    }

    // ---------------- Lượt khám

    [HttpGet("visits")]
    public async Task<IActionResult> Visits()
    {
        var visits = await _db.Encounters.AsNoTracking().Include(e => e.Department).Include(e => e.MainIcd)
            .Where(e => e.PatientId == PatientId && Finished.Contains(e.Status)).OrderByDescending(e => e.ReceivedAt).Take(50).ToListAsync();
        return Ok(visits.Select(e => new
        {
            e.Id, e.Number, e.ReceivedAt, type = e.Type.GetDisplayName(), department = e.Department?.Name,
            diagnosis = e.DiagnosisText ?? e.MainIcd?.Name,
        }));
    }

    [HttpGet("visits/{id:int}")]
    public async Task<IActionResult> Visit(int id)
    {
        var me = PatientId;
        var e = await _db.Encounters.AsNoTracking().Include(x => x.Department).Include(x => x.MainIcd).Include(x => x.Doctor)
            .FirstOrDefaultAsync(x => x.Id == id && x.PatientId == me && Finished.Contains(x.Status));
        if (e == null) return NotFound();
        var results = await _db.OrderItems.AsNoTracking().Include(i => i.ServiceItem).Include(i => i.Results).ThenInclude(r => r.LabParameter)
            .Where(i => i.ServiceOrder!.EncounterId == id && i.Status == OrderItemStatus.Completed && i.ApprovedById != null)
            .OrderBy(i => i.ResultAt).AsSplitQuery().ToListAsync();
        var medicines = await _db.PrescriptionItems.AsNoTracking().Include(i => i.Drug)
            .Where(i => i.Prescription!.EncounterId == id && i.Prescription.Status != PrescriptionStatus.Cancelled).OrderBy(i => i.Id).ToListAsync();
        await _audit.LogAsync("Người bệnh xem lượt khám", "Encounter", id, me, e.Number);
        return Ok(new
        {
            e.Id, e.Number, e.ReceivedAt, type = e.Type.GetDisplayName(), department = e.Department?.Name, doctor = e.Doctor?.DisplayName,
            diagnosis = e.DiagnosisText ?? e.MainIcd?.Name, e.Conclusion, e.Advice,
            results = results.Select(i => new
            {
                name = i.ServiceItem!.Name, i.ResultAt, text = i.ResultText, i.Conclusion,
                values = i.Results.OrderBy(r => r.LabParameter!.SortOrder).Select(r => new
                { name = r.LabParameter!.Name, r.Value, unit = r.LabParameter.Unit, reference = r.LabParameter.RefDisplay, r.Flag }),
            }),
            medicines = medicines.Select(m => new { name = m.Drug!.Name, m.Quantity, unit = m.Drug.Unit, m.Dosage }),
        });
    }

    // ---------------- Viện phí

    private sealed record Bill(Encounter Encounter, BillTotals Totals);

    /// <summary>Hồ sơ chưa quyết toán: tính tạm theo đúng công thức của quầy thu, không ghi gì vào CSDL</summary>
    private async Task<List<Bill>> OpenBillsAsync()
    {
        var open = await _db.Encounters.AsNoTracking().Include(e => e.Charges).Include(e => e.Payments)
            .Where(e => e.PatientId == PatientId && e.Status != EncounterStatus.Settled && e.Status != EncounterStatus.Cancelled)
            .AsSplitQuery().ToListAsync();
        return open.Select(e => new Bill(e, BillingCalculator.Compute(e, e.Charges, e.Payments, _cfg))).Where(b => b.Totals.Total > 0).ToList();
    }

    [HttpGet("bills")]
    public async Task<IActionResult> Bills()
    {
        var open = await OpenBillsAsync();
        var settled = await _db.Encounters.AsNoTracking().Include(e => e.Department)
            .Where(e => e.PatientId == PatientId && e.Status == EncounterStatus.Settled).OrderByDescending(e => e.ReceivedAt).Take(50).ToListAsync();
        return Ok(open.OrderByDescending(b => b.Encounter.ReceivedAt)
            .Select(b => new { b.Encounter.Id, b.Encounter.Number, b.Encounter.ReceivedAt, settled = false, total = b.Totals.Total, insurance = b.Totals.InsurancePays, patient = b.Totals.PatientPays, due = b.Totals.Due })
            .Concat(settled.Select(e => new { e.Id, e.Number, e.ReceivedAt, settled = true, total = e.TotalCost, insurance = e.InsurancePays, patient = e.PatientPays, due = 0m })));
    }

    [HttpGet("bills/{id:int}")]
    public async Task<IActionResult> BillDetail(int id)
    {
        var e = await _db.Encounters.AsNoTracking().Include(x => x.Charges).Include(x => x.Payments)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id && x.PatientId == PatientId && x.Status != EncounterStatus.Cancelled);
        if (e == null) return NotFound();
        var t = e.Status == EncounterStatus.Settled ? null : BillingCalculator.Compute(e, e.Charges, e.Payments, _cfg);
        var due = t?.Due ?? 0;
        object? transfer = null;
        if (due > 0 && !string.IsNullOrWhiteSpace(_cfg.BankBin) && !string.IsNullOrWhiteSpace(_cfg.BankAccountNo))
            transfer = new
            {
                payload = VietQr.Payload(_cfg.BankBin.Trim(), _cfg.BankAccountNo.Trim(), due, "HIS " + e.Number),
                accountName = _cfg.BankAccountName, accountNo = _cfg.BankAccountNo, amount = due, memo = "HIS " + e.Number,
            };
        return Ok(new
        {
            e.Id, e.Number, e.ReceivedAt, settled = e.Status == EncounterStatus.Settled,
            total = t?.Total ?? e.TotalCost, insurance = t?.InsurancePays ?? e.InsurancePays, patient = t?.PatientPays ?? e.PatientPays, due, transfer,
            lines = e.Charges.Where(c => !c.IsCancelled).OrderBy(c => c.XmlGroup).ThenBy(c => c.Id).Select(c => new
            { c.Name, c.Unit, c.Quantity, c.UnitPrice, c.Amount, insurance = c.InsurancePays, patient = c.PatientCoPay + c.PatientSelfPay }),
            payments = e.Payments.Where(p => !p.IsCancelled).OrderBy(p => p.PaidAt).Select(p => new
            { p.Number, kind = p.Kind.GetDisplayName(), method = p.Method.GetDisplayName(), p.Amount, p.PaidAt }),
        });
    }

    // ---------------- Lịch hẹn, số chờ

    [HttpGet("appointments")]
    public async Task<IActionResult> Appointments()
    {
        var list = await _db.Appointments.AsNoTracking().Include(a => a.Room).Include(a => a.Doctor).Where(a => a.PatientId == PatientId)
            .OrderByDescending(a => a.ScheduledAt).Take(30).ToListAsync();
        var today = DateTime.Today;
        var tickets = await _db.QueueTickets.AsNoTracking().Where(t => t.Date == today && t.Appointment!.PatientId == PatientId)
            .Select(t => new { t.AppointmentId, t.Number }).ToListAsync();
        var ids = list.Select(a => a.Id).ToList();
        var paid = await _db.PaymentOrders.Where(o => ids.Contains(o.AppointmentId) && o.Status == PaymentOrderStatus.Paid)
            .Select(o => new { o.AppointmentId, o.Amount }).ToListAsync();
        return Ok(list.Select(a => new
        {
            a.Id, a.Number, a.ScheduledAt, room = a.Room!.Name, doctor = a.Doctor?.FullName, a.Reason,
            payToken = a.PayToken, paid = paid.Where(o => o.AppointmentId == a.Id).Sum(o => o.Amount), status = a.Status.GetDisplayName(),
            ticket = tickets.FirstOrDefault(t => t.AppointmentId == a.Id)?.Number,
            canCancel = a.Status == AppointmentStatus.Booked && a.ScheduledAt > DateTime.Now,
            canCheckIn = _cfg.KioskEnabled && a.Status == AppointmentStatus.Booked && a.ScheduledAt.Date == today && !tickets.Any(t => t.AppointmentId == a.Id),
        }));
    }

    [HttpPost("appointments")]
    public async Task<IActionResult> Book(BookRequest request)
    {
        try
        {
            var a = await _portal.BookAsync(PatientId, request.RoomId, request.ScheduledAt, request.Phone, request.Reason, request.DoctorId);
            return Ok(new { a.Id, a.Number, a.ScheduledAt, a.PayToken });
        }
        catch (BusinessException ex) { this.Rollback(_db); return Error(400, ex.Message); }
    }

    [HttpPost("appointments/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        try { return await _portal.CancelAsync(PatientId, id) ? NoContent() : NotFound(); }
        catch (BusinessException ex) { this.Rollback(_db); return Error(400, ex.Message); }
    }

    /// <summary>Lấy số tiếp đón cho lịch hẹn hôm nay, như ở kiosk</summary>
    [HttpPost("appointments/{id:int}/ticket")]
    public async Task<IActionResult> Ticket(int id)
    {
        if (!_cfg.KioskEnabled) return NotFound();
        var today = DateTime.Today;
        var a = await _db.Appointments.FirstOrDefaultAsync(x => x.Id == id && x.PatientId == PatientId);
        if (a == null) return NotFound();
        if (a.Status != AppointmentStatus.Booked || a.ScheduledAt.Date != today) return Error(400, L("Chỉ lấy số được cho lịch hẹn hôm nay chưa đến."));
        var t = await KioskController.IssueAsync(_db, false, a.Id, DateTime.Now);
        return Ok(new { t.Number });
    }

    [HttpGet("vaccinations")]
    public async Task<IActionResult> Vaccinations() => Ok(await _db.Vaccinations.AsNoTracking()
        .Where(v => v.PatientId == PatientId && v.GivenAt != null && !v.IsCancelled).OrderByDescending(v => v.GivenAt)
        .Select(v => new { v.Vaccine, v.DoseNo, v.LotNo, v.GivenAt, v.Site, v.Reaction, v.NextDueDate }).ToListAsync());
}
