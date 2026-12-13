using HIS.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Controllers;

/// <summary>Tiêm chủng: khám sàng lọc, ghi mũi tiêm, lịch hẹn mũi sau</summary>
[Authorize(Roles = AppRoles.Clinical)]
public class VaccinationController : Controller
{
    private readonly HisDbContext _db;
    private readonly VaccinationService _service;
    private readonly AuditService _audit;
    public VaccinationController(HisDbContext db, VaccinationService service, AuditService audit) { _db = db; _service = service; _audit = audit; }

    public async Task<IActionResult> Index(string? q)
    {
        ViewBag.Q = q;
        ViewBag.Patients = string.IsNullOrWhiteSpace(q) ? new List<Patient>() : await PatientsController.Filter(_db, q).OrderBy(p => p.FullName).Take(30).ToListAsync();
        var today = DateTime.Today;
        ViewBag.Waiting = await _db.Vaccinations.Include(v => v.Patient)
            .Where(v => !v.IsCancelled && v.Eligible && v.GivenAt == null && v.ScreenedAt >= today).OrderBy(v => v.ScreenedAt).ToListAsync();
        return View(await _service.DueAsync(today));
    }

    public async Task<IActionResult> Patient(int id)
    {
        var p = await _db.Patients.FindAsync(id);
        if (p == null) return NotFound();
        ViewBag.Rows = await _db.Vaccinations.Include(v => v.GivenBy).Include(v => v.ScreenedBy).Where(v => v.PatientId == id).OrderByDescending(v => v.ScreenedAt).ToListAsync();
        await _audit.LogAsync("Xem hồ sơ tiêm chủng", "Patient", id, id);
        return View(p);
    }

    [HttpPost]
    public async Task<IActionResult> Screen(int id, ScreeningInput input)
    {
        await _service.ScreenAsync(id, input);
        TempData["Success"] = input.Eligible ? L("Đã ghi khám sàng lọc: đủ điều kiện tiêm.") : L("Đã ghi khám sàng lọc: hoãn tiêm.");
        return RedirectToAction(nameof(Patient), new { id });
    }

    private async Task<Vaccination?> Row(int id) => await _db.Vaccinations.FindAsync(id);

    [HttpPost]
    public async Task<IActionResult> Give(int id, string? site, DateTime? nextDue)
    {
        if (await Row(id) is not { } v) return NotFound();
        await _service.GiveAsync(v, site, nextDue);
        TempData["Success"] = L("Đã ghi mũi tiêm. Theo dõi người bệnh ít nhất 30 phút.");
        return RedirectToAction(nameof(Patient), new { id = v.PatientId });
    }

    [HttpPost]
    public async Task<IActionResult> Reaction(int id, string? reaction)
    {
        if (await Row(id) is not { } v) return NotFound();
        await _service.ReactionAsync(v, reaction);
        return RedirectToAction(nameof(Patient), new { id = v.PatientId });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        if (await Row(id) is not { } v) return NotFound();
        await _service.CancelAsync(v, reason);
        return RedirectToAction(nameof(Patient), new { id = v.PatientId });
    }

    public async Task<IActionResult> Certificate(int id)
    {
        var p = await _db.Patients.FindAsync(id);
        if (p == null) return NotFound();
        ViewBag.Rows = await _db.Vaccinations.Where(v => v.PatientId == id && !v.IsCancelled && v.GivenAt != null).OrderBy(v => v.GivenAt).ToListAsync();
        await _audit.LogAsync("In xác nhận tiêm chủng", "Patient", id, id);
        return View(p);
    }
}

/// <summary>Kho máu</summary>
[Authorize(Roles = AppRoles.Clinical + "," + AppRoles.LabTech)]
public class BloodController : Controller
{
    private readonly HisDbContext _db;
    private readonly BloodService _service;
    public BloodController(HisDbContext db, BloodService service) { _db = db; _service = service; }

    public async Task<IActionResult> Index(bool all = false)
    {
        ViewBag.All = all;
        var query = _db.BloodUnits.AsQueryable();
        if (!all) query = query.Where(u => u.Status == BloodUnitStatus.InStock || u.Status == BloodUnitStatus.Issued);
        return View((await Grids.Blood.ApplyAsync(query, HttpContext, 50, x => x.OrderBy(u => u.Status).ThenBy(u => u.ExpiryDate))).Items.ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Receive(string? code, BloodComponent component, BloodGroup group, int volumeMl, DateTime? expiry, string? source)
    {
        var unit = await _service.ReceiveAsync(code, component, group, volumeMl, expiry, source);
        TempData["Success"] = L("Đã nhập túi máu {0}.", unit.Code);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Discard(int id, string? reason)
    {
        var unit = await _db.BloodUnits.FindAsync(id);
        if (unit == null) return NotFound();
        await _service.DiscardAsync(unit, reason);
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Truyền máu của một đợt điều trị. id = hồ sơ, nên bộ lọc quyền truy cập bệnh án áp dụng.</summary>
[Authorize(Roles = AppRoles.Clinical + "," + AppRoles.LabTech)]
public class TransfusionController : Controller
{
    private readonly HisDbContext _db;
    private readonly BloodService _service;
    public TransfusionController(HisDbContext db, BloodService service) { _db = db; _service = service; }

    private Task<Encounter?> Load(int id) => _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == id);

    public async Task<IActionResult> Index(int id)
    {
        var enc = await Load(id);
        if (enc == null) return NotFound();
        var today = DateTime.Today;
        var units = await _db.BloodUnits.Where(u => u.Status == BloodUnitStatus.InStock && u.ExpiryDate >= today).OrderBy(u => u.ExpiryDate).ToListAsync();
        ViewBag.Units = enc.Patient!.BloodGroup is { } g ? units.Where(u => BloodRules.Compatible(u.Component, u.Group, g)).ToList() : new List<BloodUnit>();
        ViewBag.Rows = await _db.Transfusions.Include(t => t.BloodUnit).Include(t => t.IssuedBy).Include(t => t.Nurse).Include(t => t.Checker)
            .Where(t => t.EncounterId == id).OrderByDescending(t => t.IssuedAt).ToListAsync();
        ViewBag.Checkers = await _db.Users.Where(u => u.IsActive && (u.Role == AppRoles.Doctor || u.Role == AppRoles.Nurse)).OrderBy(u => u.FullName).ToListAsync();
        return View(enc);
    }

    [HttpPost]
    public async Task<IActionResult> Group(int id, BloodGroup group)
    {
        var enc = await Load(id);
        if (enc == null) return NotFound();
        await _service.SetGroupAsync(enc.Patient!, group);
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Issue(int id, int unitId, string? crossmatch, bool compatible)
    {
        var enc = await Load(id);
        if (enc == null) return NotFound();
        await _service.IssueAsync(enc, unitId, crossmatch, compatible);
        TempData["Success"] = L("Đã phát máu cho người bệnh.");
        return RedirectToAction(nameof(Index), new { id });
    }

    private async Task<Transfusion?> Row(int encounterId, int transfusionId) =>
        await _db.Transfusions.Include(t => t.Encounter).FirstOrDefaultAsync(t => t.Id == transfusionId && t.EncounterId == encounterId);

    [HttpPost]
    public async Task<IActionResult> Start(int id, int transfusionId, int checkerId)
    {
        if (await Row(id, transfusionId) is not { } t) return NotFound();
        await _service.StartAsync(t, checkerId);
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Finish(int id, int transfusionId, string? reaction)
    {
        if (await Row(id, transfusionId) is not { } t) return NotFound();
        await _service.FinishAsync(t, reaction);
        return RedirectToAction(nameof(Index), new { id });
    }
}

/// <summary>Quản lý sử dụng kháng sinh: duyệt đơn và báo cáo sử dụng</summary>
[Authorize(Roles = Reviewers)]
public class AntibioticController : Controller
{
    public const string Reviewers = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor + "," + AppRoles.Pharmacist;
    private readonly HisDbContext _db;
    private readonly AntibioticService _service;
    public AntibioticController(HisDbContext db, AntibioticService service) { _db = db; _service = service; }

    public async Task<IActionResult> Index()
    {
        var query = _db.AntibioticRequests.Include(r => r.Drug).Include(r => r.ReviewedBy)
            .Include(r => r.Prescription!).ThenInclude(p => p.Encounter!).ThenInclude(e => e.Patient)
            .Include(r => r.Prescription!).ThenInclude(p => p.Doctor)
            .Where(r => r.Prescription!.Status != PrescriptionStatus.Cancelled);
        ViewBag.Done = (await Grids.AntibioticDone.ApplyAsync(query.Where(r => r.Status != AntibioticStatus.Pending), HttpContext, 50,
            x => x.OrderByDescending(r => r.ReviewedAt))).Items.ToList();
        return View(await query.Where(r => r.Status == AntibioticStatus.Pending).OrderBy(r => r.RequestedAt).Take(200).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Review(int id, bool approve, string? note)
    {
        await _service.ReviewAsync(id, approve, note);
        TempData["Success"] = approve ? L("Đã duyệt.") : L("Đã từ chối.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Usage(DateTime? from, DateTime? to)
    {
        var f = (from ?? DateTime.Today.AddDays(-29)).Date;
        var t = (to ?? DateTime.Today).Date;
        ViewBag.From = f; ViewBag.To = t;
        return View(await _service.UsageAsync(f, t));
    }
}

/// <summary>Thiết bị y tế và tài sản</summary>
[Authorize(Roles = AppRoles.Managers)]
public class EquipmentController : Controller
{
    private readonly HisDbContext _db;
    private readonly EquipmentService _service;
    private readonly AuditService _audit;
    public EquipmentController(HisDbContext db, EquipmentService service, AuditService audit) { _db = db; _service = service; _audit = audit; }

    public async Task<IActionResult> Index(string? q, bool due = false)
    {
        ViewBag.Q = q; ViewBag.Due = due;
        var query = due ? EquipmentService.Due(_db, DateTime.Today, 30) : _db.Equipments.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var p = Search.Pattern(q); var k = q.Trim(); query = query.Where(e => EF.Functions.ILike(e.Name, p) || e.Code == k || e.Serial == k); }
        return View(await query.Include(e => e.Department).OrderBy(e => e.Code).Take(500).ToListAsync());
    }

    public async Task<IActionResult> Edit(int id = 0)
    {
        var e = id == 0 ? new Equipment() : await _db.Equipments.FindAsync(id);
        if (e == null) return NotFound();
        ViewBag.Departments = await _db.Departments.OrderBy(d => d.Name).ToListAsync();
        return View(e);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Equipment m)
    {
        m.Id = id;
        m.Code = (m.Code ?? "").Trim();
        if (await _db.Equipments.AnyAsync(e => e.Code == m.Code && e.Id != id)) ModelState.AddModelError(nameof(m.Code), L("Mã thiết bị đã có."));
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await _db.Departments.OrderBy(d => d.Name).ToListAsync();
            return View(m);
        }
        if (id == 0) _db.Equipments.Add(m);
        else
        {
            var e = await _db.Equipments.FindAsync(id);
            if (e == null) return NotFound();
            // Tình trạng chỉ đổi qua nhật ký thiết bị
            m.Status = e.Status;
            _db.Entry(e).CurrentValues.SetValues(m);
        }
        await _db.SaveChangesAsync();
        await _audit.LogAsync(id == 0 ? "Thêm thiết bị" : "Sửa thiết bị", "Equipment", m.Id, null, m.Code);
        TempData["Success"] = L("Đã lưu.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Details(int id)
    {
        var e = await _db.Equipments.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        ViewBag.Logs = await _db.EquipmentLogs.Include(l => l.CreatedBy).Where(l => l.EquipmentId == id).OrderByDescending(l => l.Date).ThenByDescending(l => l.Id).ToListAsync();
        return View(e);
    }

    [HttpPost]
    public async Task<IActionResult> Log(int id, EquipmentEventKind kind, DateTime? date, string? note, decimal cost)
    {
        var e = await _db.Equipments.FindAsync(id);
        if (e == null) return NotFound();
        await _service.LogAsync(e, kind, date, note, cost);
        TempData["Success"] = L("Đã ghi nhật ký thiết bị.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
