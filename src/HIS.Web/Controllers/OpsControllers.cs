using HIS.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Controllers;

/// <summary>Sự kiện hệ thống và kênh cảnh báo</summary>
[Authorize(Roles = AppRoles.Managers)]
public class AlertsController : Controller
{
    private readonly HisDbContext _db;
    private readonly AlertSettings _cfg;
    private readonly MessageSender _sender;
    public AlertsController(HisDbContext db, IOptions<AlertSettings> cfg, MessageSender sender) { _db = db; _cfg = cfg.Value; _sender = sender; }

    public async Task<IActionResult> Index()
    {
        ViewBag.Email = _cfg.EmailEnabled;
        ViewBag.Sms = _cfg.SmsEnabled;
        ViewBag.LastBackup = await _db.SystemEvents.Where(e => e.Kind == SystemEvent.BackupOk).MaxAsync(e => (DateTime?)e.At);
        return View((await Grids.Alerts.ApplyAsync(_db.SystemEvents.Where(e => e.Kind != SystemEvent.BackupOk), HttpContext, 50, x => x.OrderByDescending(e => e.Id))).Items.ToList());
    }

    /// <summary>Gửi thử ngay để biết cấu hình đúng hay sai</summary>
    [HttpPost]
    public async Task<IActionResult> Test()
    {
        if (!_cfg.EmailEnabled && !_cfg.SmsEnabled) throw new BusinessException(L("Chưa cấu hình kênh cảnh báo nào."));
        var errors = new List<string>();
        const string text = "[HIS] Tin thử cảnh báo hệ thống.";
        if (_cfg.EmailEnabled)
            try { await _sender.SendEmailAsync(_cfg, AlertSettings.Split(_cfg.EmailTo), "[HIS] Tin thử", text); }
            catch (Exception ex) { errors.Add("email: " + ex.Message); }
        if (_cfg.SmsEnabled)
            foreach (var phone in AlertSettings.Split(_cfg.SmsTo))
                try { await _sender.SendSmsAsync(_cfg, phone, text); }
                catch (Exception ex) { errors.Add("sms: " + ex.Message); }
        if (errors.Count > 0) TempData["Error"] = L("Gửi thử không thành công: {0}", string.Join("; ", errors));
        else TempData["Success"] = L("Đã gửi tin thử.");
        return RedirectToAction(nameof(Index));
    }
}
