using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Hàng đợi phòng khám</summary>
[Authorize(Roles = AppRoles.Clinical)]
public class ExamController : Controller
{
    private readonly HisDbContext _db;
    private readonly EncounterAccessService _access;
    public ExamController(HisDbContext db, EncounterAccessService access) { _db = db; _access = access; }

    public async Task<IActionResult> Index(int? roomId, string? view)
    {
        var rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        if (roomId == null && Request.Cookies.TryGetValue("his.room", out var c) && int.TryParse(c, out var saved)) roomId = saved;
        roomId ??= rooms.FirstOrDefault()?.Id;
        if (roomId.HasValue) Response.Cookies.Append("his.room", roomId.Value.ToString(), new CookieOptions { Expires = DateTimeOffset.Now.AddDays(30) });
        var today = DateTime.Today;
        var query = _db.Encounters.Include(e => e.Patient).Include(e => e.Doctor).Include(e => e.MainIcd).Where(e => e.ExamRoomId == roomId);
        query = view == "done"
            ? query.Where(e => e.ReceivedAt >= today && e.Status != EncounterStatus.Waiting && e.Status != EncounterStatus.InExam && e.Status != EncounterStatus.Cancelled)
            : query.Where(e => e.Status == EncounterStatus.Waiting || e.Status == EncounterStatus.InExam);
        var list = await query.OrderByDescending(e => e.IsEmergency).ThenBy(e => e.ReceivedAt.Date).ThenBy(e => e.QueueNo).ToListAsync();
        var encIds = list.Select(e => e.Id).ToList();
        ViewBag.ClsStatus = (await _db.OrderItems.Where(i => encIds.Contains(i.ServiceOrder!.EncounterId) && i.Status != OrderItemStatus.Cancelled)
                .Select(i => new { i.ServiceOrder!.EncounterId, i.Status }).ToListAsync())
            .GroupBy(x => x.EncounterId).ToDictionary(g => g.Key, g => (Done: g.Count(x => x.Status == OrderItemStatus.Completed), Total: g.Count()));
        ViewBag.Hidden = await _access.HiddenAsync(User, encIds);
        ViewBag.Rooms = rooms; ViewBag.RoomId = roomId; ViewBag.View = view;
        return View(list);
    }
}

/// <summary>Danh sách người bệnh nội trú & sơ đồ giường</summary>
[Authorize(Roles = AppRoles.Clinical + "," + AppRoles.Cashier)]
public class InpatientController : Controller
{
    private readonly HisDbContext _db;
    private readonly InpatientService _inpatient;
    private readonly EncounterAccessService _access;
    public InpatientController(HisDbContext db, InpatientService inpatient, EncounterAccessService access) { _db = db; _inpatient = inpatient; _access = access; }

    public async Task<IActionResult> Index(int? departmentId)
    {
        var depts = await _db.Departments.Where(d => d.HasBeds && d.IsActive).OrderBy(d => d.Name).ToListAsync();
        departmentId ??= User.GetDepartmentId() is int my && depts.Any(d => d.Id == my) ? my : null;
        var query = _db.Encounters.Include(e => e.Patient).Include(e => e.Department).Include(e => e.MainIcd).Include(e => e.Doctor)
            .Where(e => e.Status == EncounterStatus.Admitted || e.Status == EncounterStatus.Discharged);
        if (departmentId.HasValue) query = query.Where(e => e.DepartmentId == departmentId);
        var list = await query.OrderBy(e => e.Status).ThenBy(e => e.AdmittedAt).ToListAsync();
        var occupied = await _inpatient.OccupiedBedsAsync();
        var beds = await _db.Beds.Include(b => b.Room).ThenInclude(r => r!.Department).Include(b => b.ServiceItem)
            .Where(b => b.IsActive && (departmentId == null || b.Room!.DepartmentId == departmentId)).OrderBy(b => b.Code).ToListAsync();
        var ids = list.Select(e => e.Id).ToList();
        var deposits = (await _db.Payments.Where(p => ids.Contains(p.EncounterId) && !p.IsCancelled && p.Kind == PaymentKind.Deposit)
            .Select(p => new { p.EncounterId, p.Amount }).ToListAsync()).GroupBy(x => x.EncounterId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var costs = (await _db.Charges.Where(c => ids.Contains(c.EncounterId) && !c.IsCancelled).Select(c => new { c.EncounterId, c.Quantity, c.UnitPrice }).ToListAsync())
            .GroupBy(x => x.EncounterId).ToDictionary(g => g.Key, g => g.Sum(x => Math.Round(x.Quantity * x.UnitPrice, 0)));
        ViewBag.Departments = depts; ViewBag.DepartmentId = departmentId; ViewBag.Beds = beds; ViewBag.Occupied = occupied;
        ViewBag.Deposits = deposits; ViewBag.Costs = costs;
        ViewBag.Hidden = await _access.HiddenAsync(User, ids);
        ViewBag.Patients = (await _db.Encounters.Include(e => e.Patient).Where(e => occupied.Values.Contains(e.Id)).ToListAsync()).ToDictionary(e => e.Id);
        return View(list);
    }
}
