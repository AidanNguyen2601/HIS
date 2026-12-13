using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

[Authorize(Roles = AppRoles.Reception + "," + AppRoles.Cashier + "," + AppRoles.Insurance)]
public class PatientsController : Controller
{
    private readonly HisDbContext _db;
    private readonly ReceptionService _reception;
    private readonly AuditService _audit;
    private readonly EncounterAccessService _access;
    public PatientsController(HisDbContext db, ReceptionService reception, AuditService audit, EncounterAccessService access) { _db = db; _reception = reception; _audit = audit; _access = access; }

    public static IQueryable<Patient> Filter(HisDbContext db, string? q)
    {
        var query = db.Patients.Where(p => p.MergedIntoId == null);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim();
            var pattern = Search.Pattern(k);
            query = query.Where(p => EF.Functions.ILike(p.FullName, pattern) || p.Code == k.ToUpper() || p.IdentityNo == k || p.Phone == k || p.InsuranceCardNo == k.ToUpper());
        }
        return query;
    }

    public async Task<IActionResult> Index([FromServices] PreferenceService prefs, string? q, int page = 1)
    {
        var query = Filter(_db, q);
        var total = await query.CountAsync();
        var size = await prefs.PageSizeAsync(User.GetUserId(), "patients", 30);
        var items = await query.OrderByDescending(p => p.Id).Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync();
        ViewBag.Q = q;
        return View(new PagedList<Patient>(items, total, Math.Max(1, page), size));
    }

    [Authorize(Roles = AppRoles.MedicalRecord + "," + AppRoles.Receptionist + "," + AppRoles.Cashier)]
    public async Task<IActionResult> Details(int id)
    {
        var p = await _db.Patients.FindAsync(id);
        if (p == null) return NotFound();
        if (p.MergedIntoId != null) return RedirectToAction(nameof(Details), new { id = p.MergedIntoId });
        ViewBag.Encounters = await _db.Encounters.Include(e => e.MainIcd).Include(e => e.Department).Include(e => e.Doctor)
            .Where(e => e.PatientId == id).OrderByDescending(e => e.ReceivedAt).ToListAsync();
        ViewBag.Hidden = await _access.HiddenAsync(User, ((List<Encounter>)ViewBag.Encounters).Select(e => e.Id));
        ViewBag.Audit = User.InAny(AppRoles.Managers)
            ? await _db.AuditLogs.Where(a => a.PatientId == id).OrderByDescending(a => a.At).Take(50).ToListAsync()
            : new List<AuditLog>();
        ViewBag.Consents = await _db.PatientConsents.Include(c => c.RecordedBy).Where(c => c.PatientId == id).OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync();
        ViewBag.Portal = await _db.PortalAccounts.FirstOrDefaultAsync(a => a.PatientId == id);
        ViewBag.Changes = User.InAny(AppRoles.Managers)
            ? await _db.RecordChanges.Where(c => c.PatientId == id && c.Entity == nameof(Patient)).OrderByDescending(c => c.At).Take(50).ToListAsync()
            : new List<RecordChange>();
        await _audit.LogAsync("Xem hồ sơ bệnh nhân", "Patient", id, id);
        return View(p);
    }

    [Authorize(Roles = AppRoles.Reception)]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.Patients.FindAsync(id);
        return p == null ? NotFound() : View(p);
    }

    [Authorize(Roles = AppRoles.Reception), HttpPost]
    public async Task<IActionResult> Edit(int id, Patient form)
    {
        form.Id = id;
        ModelState.Remove(nameof(Patient.Code));
        if (!ModelState.IsValid) return View(form);
        try
        {
            await _reception.SavePatientAsync(form);
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(form);
        }
        await _audit.LogAsync("Sửa thông tin bệnh nhân", "Patient", id, id);
        TempData["Success"] = L("Đã cập nhật thông tin bệnh nhân.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
