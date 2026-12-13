using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Truy cập khẩn cấp bệnh án ngoài phạm vi khoa</summary>
[Authorize(Roles = AppRoles.Doctor + "," + AppRoles.Nurse)]
public class AccessController : Controller
{
    private readonly HisDbContext _db;
    private readonly EncounterAccessService _access;
    private readonly AuditService _audit;
    public AccessController(HisDbContext db, EncounterAccessService access, AuditService audit) { _db = db; _access = access; _audit = audit; }

    private async Task<Encounter?> GetAsync(int id) =>
        await _db.Encounters.Include(e => e.Patient).Include(e => e.Department).FirstOrDefaultAsync(e => e.Id == id);

    public async Task<IActionResult> Emergency(int id, string? returnUrl)
    {
        var enc = await GetAsync(id);
        if (enc == null) return NotFound();
        ViewBag.ReturnUrl = returnUrl;
        return View(enc);
    }

    [HttpPost]
    public async Task<IActionResult> Emergency(int id, string? returnUrl, string? reason)
    {
        var enc = await GetAsync(id);
        if (enc == null) return NotFound();
        await _access.GrantEmergencyAsync(User.GetUserId(), id, reason);
        await _audit.LogAsync("Truy cập khẩn cấp", "Encounter", id, enc.PatientId, $"{enc.Number} – {reason!.Trim()}");
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Details", "Encounter", new { id });
    }
}
