using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Nhắc lịch hẹn trước 24 giờ qua cổng tin nhắn (SMS hoặc dịch vụ trung gian Zalo). Nội dung không chứa thông tin bệnh.</summary>
public class ReminderService
{
    public const int MaxAttempts = 3;
    private readonly HisDbContext _db;
    private readonly MessageSender _sender;
    private readonly AlertSettings _channel;
    private readonly HisSettings _his;
    public ReminderService(HisDbContext db, MessageSender sender, IOptions<AlertSettings> channel, IOptions<HisSettings> his)
    { _db = db; _sender = sender; _channel = channel.Value; _his = his.Value; }

    public static string Message(HisSettings his, Appointment a) =>
        $"{his.HospitalName}: nhac lich hen kham {a.Number} luc {a.ScheduledAt:HH:mm dd/MM/yyyy}.{(his.Phone.Length > 0 ? " Can doi lich, goi " + his.Phone + "." : "")}";

    /// <summary>Chỉ gửi trong khung 7–20 giờ. Trả về số tin đã gửi.</summary>
    public async Task<int> SendDueAsync(DateTime now, CancellationToken ct = default)
    {
        if (!_his.SmsReminders || _channel.SmsWebhookUrl.Length == 0 || now.Hour is < 7 or >= 20) return 0;
        var until = now.AddHours(24);
        var due = await _db.Appointments.Where(a => a.Status == AppointmentStatus.Booked && a.RemindedAt == null && a.ReminderAttempts < MaxAttempts
            && a.ScheduledAt > now && a.ScheduledAt <= until).OrderBy(a => a.ScheduledAt).Take(100).ToListAsync(ct);
        var sent = 0;
        foreach (var a in due)
        {
            a.ReminderAttempts++;
            try { await _sender.SendSmsAsync(_channel, a.Phone, Message(_his, a), ct); a.RemindedAt = now; sent++; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { }
            await _db.SaveChangesAsync(ct);
        }
        return sent;
    }
}

public class ReminderWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ReminderWorker> _log;
    public ReminderWorker(IServiceScopeFactory scopes, ILogger<ReminderWorker> log) { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ReminderService>().SendDueAsync(DateTime.Now, stop);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { _log.LogError(ex, "Không gửi được tin nhắc lịch hẹn"); }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }
}
