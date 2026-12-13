using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Cấu hình cảnh báo sự cố (appsettings.json → "Alerts"). Để trống Host / WebhookUrl thì tắt kênh đó.</summary>
public class AlertSettings
{
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    /// <summary>STARTTLS. Cổng TLS ngầm định (465) chưa hỗ trợ.</summary>
    public bool SmtpTls { get; set; } = true;
    public string SmtpUser { get; set; } = "";
    public string SmtpPassword { get; set; } = "";
    public string EmailFrom { get; set; } = "";
    public string EmailTo { get; set; } = "";
    /// <summary>Địa chỉ nhận POST JSON {"to":"…","message":"…"} của cổng SMS / dịch vụ trung gian</summary>
    public string SmsWebhookUrl { get; set; } = "";
    public string SmsApiKey { get; set; } = "";
    public string SmsTo { get; set; } = "";
    public int DiskFreeMinPercent { get; set; } = 10;
    public int BackupMaxAgeHours { get; set; } = 26;

    public bool EmailEnabled => SmtpHost.Length > 0 && EmailFrom.Length > 0 && Split(EmailTo).Length > 0;
    public bool SmsEnabled => SmsWebhookUrl.Length > 0 && Split(SmsTo).Length > 0;
    public static string[] Split(string list) => list.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Gửi một thông báo tới các kênh đã cấu hình. Nội dung không được chứa dữ liệu người bệnh.</summary>
public class MessageSender
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public virtual async Task SendEmailAsync(AlertSettings cfg, string[] to, string subject, string body, CancellationToken ct = default)
    {
        using var client = new SmtpClient(cfg.SmtpHost, cfg.SmtpPort) { EnableSsl = cfg.SmtpTls, Timeout = 20_000 };
        if (cfg.SmtpUser.Length > 0) client.Credentials = new NetworkCredential(cfg.SmtpUser, cfg.SmtpPassword);
        using var message = new MailMessage { From = new MailAddress(cfg.EmailFrom), Subject = subject, Body = body };
        foreach (var address in to) message.To.Add(address);
        await client.SendMailAsync(message, ct);
    }

    public virtual async Task SendSmsAsync(AlertSettings cfg, string to, string message, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, cfg.SmsWebhookUrl) { Content = JsonContent.Create(new { to, message }) };
        if (cfg.SmsApiKey.Length > 0) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + cfg.SmsApiKey);
        using var response = await Http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>Sự kiện hệ thống: ghi vào CSDL, tiến trình nền gửi đi</summary>
public class AlertService
{
    private const int MaxAttempts = 5;
    private readonly HisDbContext _db;
    private readonly AlertSettings _cfg;
    private readonly MessageSender _sender;
    public AlertService(HisDbContext db, IOptions<AlertSettings> cfg, MessageSender sender) { _db = db; _cfg = cfg.Value; _sender = sender; }

    /// <summary>Thêm cảnh báo nếu trong 24 giờ qua chưa có cảnh báo cùng khóa. Không tự lưu.</summary>
    public static async Task RaiseAsync(HisDbContext db, string kind, string key, string message)
    {
        var since = DateTime.Now.AddHours(-24);
        if (db.SystemEvents.Local.Any(e => e.Kind == kind && e.Key == key) || await db.SystemEvents.AnyAsync(e => e.Kind == kind && e.Key == key && e.At > since)) return;
        db.SystemEvents.Add(new SystemEvent { Kind = kind, Key = key, Message = message.Length > 500 ? message[..500] : message });
    }

    public async Task CheckAsync(DateTime now, double? diskFreePercent)
    {
        // Chỉ cảnh báo "quá hạn sao lưu" khi đã từng có tiến trình sao lưu báo về
        var last = await _db.SystemEvents.Where(e => e.Kind == SystemEvent.BackupOk).MaxAsync(e => (DateTime?)e.At);
        if (last != null && last < now.AddHours(-_cfg.BackupMaxAgeHours))
            await RaiseAsync(_db, "backup-stale", "backup", $"Chưa có bản sao lưu mới kể từ {last:dd/MM/yyyy HH:mm}.");
        if (diskFreePercent < _cfg.DiskFreeMinPercent)
            await RaiseAsync(_db, "disk-low", "disk", $"Ổ đĩa máy chủ còn {diskFreePercent:0}% trống.");
        var due = await EquipmentService.Due(_db, now, 7).CountAsync();
        if (due > 0)
            await RaiseAsync(_db, "equipment-due", "equipment", $"Có {due} thiết bị quá hạn hoặc sắp đến hạn bảo dưỡng, hiệu chuẩn.");
        await _db.SaveChangesAsync();
    }

    public async Task<int> DispatchAsync(DateTime now, CancellationToken ct = default)
    {
        if (!_cfg.EmailEnabled && !_cfg.SmsEnabled) return 0;
        // Sự kiện cũ hơn một ngày không gửi nữa: bật kênh lần đầu không bị dội hàng loạt
        var since = now.AddHours(-24);
        var pending = await _db.SystemEvents.Where(e => e.NotifiedAt == null && e.Kind != SystemEvent.BackupOk && e.At > since && e.Attempts < MaxAttempts)
            .OrderBy(e => e.Id).Take(20).ToListAsync(ct);
        var sent = 0;
        foreach (var e in pending)
        {
            e.Attempts++;
            var text = $"[HIS] {e.Message} ({e.At:dd/MM HH:mm})";
            var errors = new List<string>();
            var delivered = false;
            if (_cfg.EmailEnabled)
                try { await _sender.SendEmailAsync(_cfg, AlertSettings.Split(_cfg.EmailTo), "[HIS] Cảnh báo hệ thống", text, ct); delivered = true; }
                catch (Exception ex) when (ex is not OperationCanceledException) { errors.Add("email: " + ex.Message); }
            if (_cfg.SmsEnabled)
                foreach (var phone in AlertSettings.Split(_cfg.SmsTo))
                    try { await _sender.SendSmsAsync(_cfg, phone, text, ct); delivered = true; }
                    catch (Exception ex) when (ex is not OperationCanceledException) { errors.Add("sms: " + ex.Message); }
            if (delivered) { e.NotifiedAt = now; sent++; }
            var error = string.Join("; ", errors);
            e.Error = error.Length == 0 ? null : error[..Math.Min(error.Length, 300)];
        }
        await _db.SaveChangesAsync(ct);
        return sent;
    }
}

public class AlertWorker : BackgroundService
{
    private readonly IServiceProvider _root;
    private readonly ILogger<AlertWorker> _logger;
    public AlertWorker(IServiceProvider root, ILogger<AlertWorker> logger) { _root = root; _logger = logger; }

    private static double? DiskFreePercent()
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!);
            return drive.TotalSize > 0 ? 100.0 * drive.AvailableFreeSpace / drive.TotalSize : null;
        }
        catch (IOException) { return null; }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        do
        {
            try
            {
                using var scope = _root.CreateScope();
                var alerts = scope.ServiceProvider.GetRequiredService<AlertService>();
                await alerts.CheckAsync(DateTime.Now, DiskFreePercent());
                await alerts.DispatchAsync(DateTime.Now, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { _logger.LogError(ex, "Không xử lý được cảnh báo hệ thống"); }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
