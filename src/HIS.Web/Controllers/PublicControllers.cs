using static HIS.Web.Infrastructure.Lang;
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

public static class PublicPages
{
    /// <summary>Giới hạn tần suất gửi từ cùng một địa chỉ cho các trang không cần đăng nhập</summary>
    public const string RateLimit = "public-forms";
}

/// <summary>Kiosk lấy số ở sảnh tiếp đón. Tắt thì trả 404.</summary>
[AllowAnonymous]
public class KioskController : Controller
{
    private readonly HisDbContext _db;
    private readonly HisSettings _cfg;
    public KioskController(HisDbContext db, IOptions<HisSettings> cfg) { _db = db; _cfg = cfg.Value; }

    public override void OnActionExecuting(ActionExecutingContext context) { if (!_cfg.KioskEnabled) context.Result = NotFound(); }

    public IActionResult Index() => View();

    [HttpPost, EnableRateLimiting(PublicPages.RateLimit)]
    public async Task<IActionResult> Take(bool priority, string? appointment, string? phone)
    {
        Appointment? booked = null;
        if (!string.IsNullOrWhiteSpace(appointment))
        {
            var number = appointment.Trim().ToUpperInvariant();
            var today = DateTime.Today;
            // Mã lịch hẹn đoán được nên phải khớp cả số điện thoại đã đặt
            booked = await _db.Appointments.FirstOrDefaultAsync(a => a.Number == number && a.Phone == (phone ?? "").Trim()
                && a.Status == AppointmentStatus.Booked && a.ScheduledAt >= today && a.ScheduledAt < today.AddDays(1));
            if (booked == null) { ViewBag.Error = L("Không tìm thấy lịch hẹn hôm nay khớp mã và số điện thoại."); return View(nameof(Index)); }
        }
        return View("Ticket", await IssueAsync(_db, priority, booked?.Id, DateTime.Now));
    }

    /// <summary>Cấp số tiếp theo trong ngày. Lịch hẹn đã có số thì trả lại số cũ.</summary>
    public static async Task<QueueTicket> IssueAsync(HisDbContext db, bool priority, int? appointmentId, DateTime now)
    {
        var day = now.Date;
        await db.LockAsync($"ticket:{day:yyyyMMdd}");
        if (appointmentId != null && await db.QueueTickets.Include(t => t.Appointment).FirstOrDefaultAsync(t => t.Date == day && t.AppointmentId == appointmentId) is { } old)
            return old;
        var number = (await db.QueueTickets.Where(t => t.Date == day).MaxAsync(t => (int?)t.Number) ?? 0) + 1;
        var ticket = new QueueTicket { Date = day, Number = number, Priority = priority, AppointmentId = appointmentId, CreatedAt = now };
        db.QueueTickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket;
    }
}

/// <summary>Đặt lịch khám trực tuyến. Tắt thì trả 404.</summary>
[AllowAnonymous]
public class BookingController : Controller
{
    public const int MaxDaysAhead = 30, MaxOpenPerPhone = 2;
    private readonly HisDbContext _db;
    private readonly AppointmentService _appointments;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    public BookingController(HisDbContext db, AppointmentService appointments, AuditService audit, IOptions<HisSettings> cfg)
    { _db = db; _appointments = appointments; _audit = audit; _cfg = cfg.Value; }

    public override void OnActionExecuting(ActionExecutingContext context) { if (!_cfg.OnlineBookingEnabled) context.Result = NotFound(); }

    private async Task<IActionResult> FormAsync()
    {
        ViewBag.Rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        return View(nameof(Index));
    }

    public Task<IActionResult> Index() => FormAsync();

    [HttpPost, EnableRateLimiting(PublicPages.RateLimit)]
    public async Task<IActionResult> Book(string? fullName, string? phone, int roomId, DateTime scheduledAt, string? reason, string? website)
    {
        try
        {
            // Ô "website" bị ẩn với người dùng; chương trình tự động thường điền vào
            if (!string.IsNullOrEmpty(website)) throw new BusinessException(L("Không đặt được lịch."));
            phone = (phone ?? "").Trim();
            if (phone.Length is < 9 or > 11 || !phone.All(char.IsAsciiDigit)) throw new BusinessException(L("Số điện thoại gồm 9 đến 11 chữ số."));
            if ((fullName ?? "").Trim().Length is < 3 or > 100) throw new BusinessException(L("Nhập họ và tên."));
            if (reason?.Length > 500) throw new BusinessException(L("Lý do khám dài quá 500 ký tự."));
            if (scheduledAt > DateTime.Today.AddDays(MaxDaysAhead + 1)) throw new BusinessException(L("Chỉ đặt trước tối đa {0} ngày.", MaxDaysAhead));
            await _db.LockAsync("booking:" + phone);
            var now = DateTime.Now;
            if (await _db.Appointments.CountAsync(a => a.Phone == phone && a.Status == AppointmentStatus.Booked && a.ScheduledAt > now) >= MaxOpenPerPhone)
                throw new BusinessException(L("Số điện thoại này đã có {0} lịch hẹn chưa khám.", MaxOpenPerPhone));
            var a = await _appointments.BookAsync(null, fullName, phone, roomId, scheduledAt, reason);
            await _audit.LogAsync("Đặt lịch trực tuyến", "Appointment", a.Id, null, a.Number);
            return View("Booked", a);
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            ViewBag.Error = ex.Message;
            return await FormAsync();
        }
    }
}

/// <summary>Quầy tiếp đón: gọi số do kiosk cấp</summary>
[Authorize(Roles = AppRoles.Reception)]
public class TicketController : Controller
{
    private readonly HisDbContext _db;
    public TicketController(HisDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        return View(await _db.QueueTickets.Include(t => t.Appointment).Include(t => t.CalledBy).Where(t => t.Date == today).OrderBy(t => t.Number).ToListAsync());
    }

    /// <summary>Gọi người kế tiếp: số ưu tiên trước, sau đó theo thứ tự</summary>
    [HttpPost]
    public async Task<IActionResult> Next(string? counter)
    {
        var today = DateTime.Today;
        await _db.LockAsync($"ticket:{today:yyyyMMdd}");
        var ticket = await _db.QueueTickets.Where(t => t.Date == today && t.CalledAt == null)
            .OrderByDescending(t => t.Priority).ThenBy(t => t.Number).FirstOrDefaultAsync()
            ?? throw new BusinessException(L("Không còn số chờ."));
        counter = counter?.Trim();
        ticket.CalledAt = DateTime.Now; ticket.CalledById = User.GetUserId(); ticket.Counter = counter is { Length: > 30 } ? counter[..30] : counter;
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã gọi số {0}.", ticket.Number);
        return RedirectToAction(nameof(Index));
    }
}
