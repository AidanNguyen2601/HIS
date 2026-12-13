using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

[Authorize(Roles = AppRoles.Reception)]
public class AppointmentController : Controller
{
    private readonly HisDbContext _db;
    private readonly AppointmentService _appointments;
    public AppointmentController(HisDbContext db, AppointmentService appointments) { _db = db; _appointments = appointments; }

    public async Task<IActionResult> Index(DateTime? date, int? patientId)
    {
        var d = (date ?? DateTime.Today).Date;
        ViewBag.Date = d;
        ViewBag.Paid = await _db.PaymentOrders.Where(o => o.Status == PaymentOrderStatus.Paid && o.Appointment!.ScheduledAt >= d && o.Appointment.ScheduledAt < d.AddDays(1))
            .GroupBy(o => o.AppointmentId).ToDictionaryAsync(g => g.Key, g => g.Sum(o => o.Amount));
        ViewBag.Patient = patientId.HasValue ? await _db.Patients.FindAsync(patientId.Value) : null;
        ViewBag.Rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        return View(await _db.Appointments.Include(a => a.Room).Include(a => a.Doctor).Include(a => a.Patient).Include(a => a.Encounter)
            .Where(a => a.ScheduledAt >= d && a.ScheduledAt < d.AddDays(1)).OrderBy(a => a.ScheduledAt).ThenBy(a => a.Id).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Book(int? patientId, string? fullName, string? phone, int roomId, DateTime scheduledAt, string? reason, int? doctorId)
    {
        var a = await _appointments.BookAsync(patientId, fullName, phone, roomId, scheduledAt, reason, doctorId);
        TempData["Success"] = L("Đã đặt lịch {0} cho {1} lúc {2}.", a.Number, a.FullName, a.ScheduledAt.ToDateTime());
        return RedirectToAction(nameof(Index), new { date = a.ScheduledAt.Iso() });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? reason, DateTime? date)
    {
        await _appointments.CancelAsync(id, reason);
        TempData["Success"] = L("Đã hủy lịch hẹn.");
        return RedirectToAction(nameof(Index), new { date = date?.Iso() });
    }
}

public record QueueRoom(int RoomId, string Room, int? Current, DateTime? CalledAt, int? CallId, List<int> Next);

/// <summary>Màn hình chờ: chỉ hiện số thứ tự, không hiện tên người bệnh</summary>
public class QueueController : Controller
{
    private readonly HisDbContext _db;
    public QueueController(HisDbContext db) => _db = db;

    public IActionResult Display() => View();

    public async Task<IActionResult> Data()
    {
        var today = DateTime.Today;
        var rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        var calls = await _db.QueueCalls.Include(c => c.Encounter).Where(c => c.CalledAt >= today).OrderByDescending(c => c.Id).ToListAsync();
        var waiting = await _db.Encounters.Where(e => e.ReceivedAt >= today && e.Status == EncounterStatus.Waiting)
            .Select(e => new { e.Id, e.ExamRoomId, e.QueueNo, e.IsEmergency }).ToListAsync();
        var called = calls.Select(c => c.EncounterId).ToHashSet();
        // Số kiosk đang được gọi ở quầy tiếp đón, hiện như một "phòng" riêng
        var tickets = await _db.QueueTickets.Where(t => t.Date == today).ToListAsync();
        var desk = tickets.Where(t => t.CalledAt != null).OrderByDescending(t => t.CalledAt).FirstOrDefault();
        var deskRoom = tickets.Count == 0 ? Array.Empty<QueueRoom>() : new[]
        {
            new QueueRoom(0, L("Quầy tiếp đón {0}", desk?.Counter ?? "").Trim(), desk?.Number, desk?.CalledAt, desk?.Id,
                tickets.Where(t => t.CalledAt == null).OrderByDescending(t => t.Priority).ThenBy(t => t.Number).Take(5).Select(t => t.Number).ToList())
        };
        return Json(deskRoom.Concat(rooms.Select(r =>
        {
            var last = calls.FirstOrDefault(c => c.RoomId == r.Id);
            return new QueueRoom(r.Id, r.Name, last?.Encounter!.QueueNo, last?.CalledAt, last?.Id,
                waiting.Where(w => w.ExamRoomId == r.Id && !called.Contains(w.Id)).OrderByDescending(w => w.IsEmergency).ThenBy(w => w.QueueNo).Take(5).Select(w => w.QueueNo).ToList());
        })));
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical + "," + AppRoles.Receptionist)]
    public async Task<IActionResult> Call(int encounterId)
    {
        var e = await _db.Encounters.FindAsync(encounterId);
        if (e?.ExamRoomId == null || e.Status is not (EncounterStatus.Waiting or EncounterStatus.InExam))
            throw new BusinessException(L("Lượt khám không còn chờ gọi."));
        _db.QueueCalls.Add(new QueueCall { RoomId = e.ExamRoomId.Value, EncounterId = e.Id, CalledAt = DateTime.Now, CalledById = User.GetUserId() });
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã gọi số {0}.", e.QueueNo);
        return RedirectToAction("Index", "Exam", new { roomId = e.ExamRoomId });
    }
}

[Authorize(Roles = AppRoles.Clinical)]
public class SurgeryController : Controller
{
    private const string Operators = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor;
    private readonly HisDbContext _db;
    private readonly SurgeryService _surgery;
    public SurgeryController(HisDbContext db, SurgeryService surgery) { _db = db; _surgery = surgery; }

    private IQueryable<Surgery> Query() => _db.Surgeries
        .Include(s => s.Encounter).ThenInclude(e => e!.Patient).Include(s => s.OperatingRoom)
        .Include(s => s.ServiceOrderItem).ThenInclude(i => i!.ServiceItem).Include(s => s.Members).ThenInclude(m => m.User);

    public async Task<IActionResult> Index(DateTime? date)
    {
        var d = (date ?? DateTime.Today).Date;
        ViewBag.Date = d;
        ViewBag.Unscheduled = await _surgery.Unscheduled().OrderBy(i => i.ServiceOrder!.OrderedAt).ToListAsync();
        return View(await Query().Where(s => s.ScheduledAt >= d && s.ScheduledAt < d.AddDays(1)).OrderBy(s => s.ScheduledAt).AsSplitQuery().ToListAsync());
    }

    public async Task<IActionResult> Schedule(int id)
    {
        var item = await _surgery.Unscheduled().FirstOrDefaultAsync(i => i.Id == id);
        if (item == null) throw new BusinessException(L("Chỉ định không còn chờ lên lịch."));
        ViewBag.Rooms = await _db.Rooms.Where(r => r.Type == RoomType.Operating && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        ViewBag.Users = await _db.Users.Where(u => u.IsActive && (u.Role == AppRoles.Doctor || u.Role == AppRoles.Nurse)).OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync();
        return View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Schedule(int id, int roomId, DateTime scheduledAt, int minutes, string? anesthesia, string? preDiagnosis, int[] userIds, SurgeryRole[] roles)
    {
        var members = userIds.Zip(roles, (u, r) => new SurgeryMemberInput(u, r)).ToList();
        var s = await _surgery.ScheduleAsync(id, roomId, scheduledAt, minutes, anesthesia, preDiagnosis, members);
        TempData["Success"] = L("Đã lên lịch.");
        return RedirectToAction(nameof(Details), new { id = s.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var s = await Query().AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        return s == null ? NotFound() : View(s);
    }

    [HttpPost, Authorize(Roles = Operators)]
    public async Task<IActionResult> Start(int id)
    {
        await _surgery.StartAsync(id);
        TempData["Success"] = L("Đã bắt đầu ca.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = Operators)]
    public async Task<IActionResult> Complete(int id, string? postDiagnosis, string? report, string? complications, string? anesthesia)
    {
        await _surgery.CompleteAsync(id, postDiagnosis, report, complications, anesthesia);
        TempData["Success"] = L("Đã hoàn thành ca và trả kết quả chỉ định.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        await _surgery.CancelAsync(id);
        TempData["Success"] = L("Đã hủy lịch.");
        return RedirectToAction(nameof(Index));
    }
}

[Authorize(Roles = AppRoles.Clinical + "," + AppRoles.Pharmacist)]
public class SupplyController : Controller
{
    private readonly HisDbContext _db;
    private readonly SupplyService _supplies;
    private readonly PharmacyService _pharmacy;
    public SupplyController(HisDbContext db, SupplyService supplies, PharmacyService pharmacy) { _db = db; _supplies = supplies; _pharmacy = pharmacy; }

    private async Task<Encounter> GetAsync(int id) =>
        await _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));

    public async Task<IActionResult> Use(int id, int? warehouseId)
    {
        var enc = await GetAsync(id);
        var warehouses = await _db.Warehouses.Where(w => w.IsActive).OrderBy(w => w.Type).ToListAsync();
        var preferred = enc.Type == EncounterType.Inpatient ? WarehouseType.Inpatient : WarehouseType.Outpatient;
        warehouseId ??= warehouses.FirstOrDefault(w => w.Type == preferred)?.Id;
        var stock = warehouseId.HasValue ? await _pharmacy.OnHandByDrugAsync(warehouseId.Value) : new Dictionary<int, decimal>();
        ViewBag.Warehouses = warehouses; ViewBag.WarehouseId = warehouseId; ViewBag.Stock = stock;
        ViewBag.Supplies = (await _db.Drugs.Where(d => d.IsSupply && d.IsActive).OrderBy(d => d.Name).ToListAsync()).Where(d => stock.GetValueOrDefault(d.Id) > 0).ToList();
        ViewBag.Used = await _db.Charges.Where(c => c.EncounterId == id && c.Source == ChargeSource.Supply).OrderBy(c => c.OrderedAt).ThenBy(c => c.Id).ToListAsync();
        return View(enc);
    }

    [HttpPost]
    public async Task<IActionResult> Use(int id, int warehouseId, List<QtyLineForm> lines)
    {
        var tx = await _supplies.UseAsync(await GetAsync(id), warehouseId, lines.Where(l => l.DrugId > 0).Select(l => new QtyLineInput(l.DrugId, l.Quantity)).ToList());
        TempData["Success"] = L("Đã xuất vật tư – phiếu {0}.", tx.Number);
        return RedirectToAction(nameof(Use), new { id, warehouseId });
    }

    [HttpPost]
    public async Task<IActionResult> Return(int id, int transactionId)
    {
        await _supplies.ReturnAsync(await GetAsync(id), transactionId);
        TempData["Success"] = L("Đã hoàn trả vật tư về kho và hủy chi phí.");
        return RedirectToAction(nameof(Use), new { id });
    }
}

public class TenderLineForm { public int DrugId { get; set; } public decimal Quantity { get; set; } public decimal UnitPrice { get; set; } }

[Authorize(Roles = AppRoles.Pharmacy)]
public class TenderController : Controller
{
    private readonly HisDbContext _db;
    public TenderController(HisDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.Suppliers = await _db.Suppliers.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Drugs = await _db.Drugs.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        return View(await _db.TenderContracts.Include(c => c.Supplier).Include(c => c.Items).OrderByDescending(c => c.ValidTo).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Create(string? number, int supplierId, string? decisionNo, DateTime validFrom, DateTime validTo, List<TenderLineForm> lines)
    {
        number = number?.Trim();
        if (string.IsNullOrEmpty(number)) throw new BusinessException(L("Nhập số hợp đồng."));
        if (await _db.TenderContracts.AnyAsync(c => c.Number == number)) throw new BusinessException(L("Số hợp đồng đã tồn tại."));
        if (!await _db.Suppliers.AnyAsync(s => s.Id == supplierId)) throw new BusinessException(L("Chọn nhà cung cấp."));
        if (validTo < validFrom) throw new BusinessException(L("Ngày hết hiệu lực phải sau ngày bắt đầu."));
        var items = lines.Where(l => l.DrugId > 0).ToList();
        if (!items.Any() || items.Any(l => l.Quantity <= 0 || l.UnitPrice <= 0)) throw new BusinessException(L("Nhập số lượng và đơn giá trúng thầu lớn hơn 0."));
        if (items.Select(l => l.DrugId).Distinct().Count() != items.Count) throw new BusinessException(L("Mỗi mặt hàng chỉ nhập một dòng."));
        var c = new TenderContract
        {
            Number = number, SupplierId = supplierId, DecisionNo = decisionNo, ValidFrom = validFrom.Date, ValidTo = validTo.Date,
            Items = items.Select(l => new TenderItem { DrugId = l.DrugId, Quantity = l.Quantity, UnitPrice = l.UnitPrice }).ToList()
        };
        _db.TenderContracts.Add(c);
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã tạo hợp đồng {0}.", c.Number);
        return RedirectToAction(nameof(Details), new { id = c.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var c = await _db.TenderContracts.Include(x => x.Supplier).Include(x => x.Items).ThenInclude(i => i.Drug).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        var ids = c.Items.Select(i => (int?)i.Id).ToList();
        ViewBag.Received = (await _db.StockLines.Where(l => ids.Contains(l.TenderItemId)).Select(l => new { l.TenderItemId, l.Quantity }).ToListAsync())
            .GroupBy(x => x.TenderItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        return View(c);
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        var c = await _db.TenderContracts.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy hợp đồng."));
        c.IsActive = !c.IsActive;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }
}
