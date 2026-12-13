using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

public class ReceiptLineForm { public int DrugId { get; set; } public string? LotNo { get; set; } public DateTime? ExpiryDate { get; set; } public decimal Quantity { get; set; } public decimal UnitCost { get; set; } }
public class QtyLineForm { public int DrugId { get; set; } public decimal Quantity { get; set; } }

/// <summary>Khoa Dược: cấp phát đơn / y lệnh, nhập kho, chuyển kho, tồn kho theo lô – hạn dùng, kiểm kê, xuất hủy</summary>
[Authorize(Roles = AppRoles.Pharmacy)]
public class PharmacyController : Controller
{
    private readonly HisDbContext _db;
    private readonly PharmacyService _pharmacy;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    public PharmacyController(HisDbContext db, PharmacyService pharmacy, AuditService audit, IOptions<HisSettings> cfg)
    { _db = db; _pharmacy = pharmacy; _audit = audit; _cfg = cfg.Value; }

    /// <summary>Hàng đợi cấp phát</summary>
    public async Task<IActionResult> Index(string? type, string? status)
    {
        var query = _db.Prescriptions.Include(p => p.Encounter).ThenInclude(e => e!.Patient).Include(p => p.Doctor).Include(p => p.Department)
            .Include(p => p.Warehouse).Include(p => p.Items).ThenInclude(i => i.Drug).AsQueryable();
        if (type == "out") query = query.Where(p => p.Type == PrescriptionType.Outpatient);
        else if (type == "in") query = query.Where(p => p.Type == PrescriptionType.Inpatient);
        if (status == "done") { var today = DateTime.Today; query = query.Where(p => p.Status == PrescriptionStatus.Dispensed && p.DispensedAt >= today); }
        else query = query.Where(p => p.Status == PrescriptionStatus.Pending && p.Encounter!.Status != EncounterStatus.Cancelled);
        ViewBag.Type = type; ViewBag.Status = status;
        return View(await query.OrderBy(p => p.PrescribedAt).Take(300).AsSplitQuery().ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Dispense(int id)
    {
        var rx = await _db.Prescriptions.Include(p => p.Encounter).Include(p => p.Items).ThenInclude(i => i.Drug).FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new BusinessException(L("Không tìm thấy đơn."));
        var tx = await _pharmacy.DispenseAsync(rx);
        await _audit.LogAsync("Cấp phát thuốc", "Prescription", rx.Id, rx.Encounter!.PatientId, $"{rx.Number} – phiếu {tx.Number}");
        TempData["Success"] = L("Đã cấp phát {0} (phiếu xuất {1}).", rx.Number, tx.Number);
        return RedirectToAction(nameof(Index), new { type = rx.Type == PrescriptionType.Outpatient ? "out" : "in" });
    }

    /// <summary>Tồn kho theo thuốc</summary>
    public async Task<IActionResult> Stock(int? warehouseId, string? q, bool lowOnly = false)
    {
        var whs = await _db.Warehouses.Where(w => w.IsActive).OrderBy(w => w.Type).ToListAsync();
        warehouseId ??= whs.FirstOrDefault()?.Id;
        var today = DateTime.Today;
        var lots = await _db.DrugLots.Where(l => l.WarehouseId == warehouseId && l.Quantity != 0).ToListAsync();
        var drugs = _db.Drugs.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var p = Search.Pattern(q); drugs = drugs.Where(d => EF.Functions.ILike(d.Name, p) || EF.Functions.ILike(d.ActiveIngredient, p) || d.Code == q.Trim()); }
        var reserved = (await _db.PrescriptionItems.Where(i => i.Prescription!.WarehouseId == warehouseId && i.Prescription.Status == PrescriptionStatus.Pending)
            .Select(i => new { i.DrugId, i.Quantity }).ToListAsync()).GroupBy(x => x.DrugId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        var rows = (await drugs.OrderBy(d => d.Name).ToListAsync()).Select(d =>
        {
            var dl = lots.Where(l => l.DrugId == d.Id).ToList();
            var valid = dl.Where(l => l.ExpiryDate >= today).Sum(l => l.Quantity);
            return new StockRow(d, valid, dl.Where(l => l.ExpiryDate < today).Sum(l => l.Quantity), reserved.GetValueOrDefault(d.Id),
                dl.Where(l => l.ExpiryDate >= today && l.Quantity > 0).Select(l => (DateTime?)l.ExpiryDate).Min(), dl.Sum(l => l.Quantity * l.UnitCost));
        }).Where(r => r.Valid != 0 || r.Expired != 0 || r.Drug.MinStock > 0).ToList();
        var wh = whs.FirstOrDefault(w => w.Id == warehouseId);
        if (lowOnly) rows = rows.Where(r => wh?.Type == WarehouseType.Main ? r.Valid < r.Drug.MinStock : r.Valid - r.Reserved < r.Drug.MinStock / 4).ToList();
        ViewBag.Warehouses = whs; ViewBag.WarehouseId = warehouseId; ViewBag.Q = q; ViewBag.LowOnly = lowOnly; ViewBag.NearDays = _cfg.NearExpiryDays;
        return View(rows);
    }

    /// <summary>Chi tiết lô của một thuốc tại một kho (kiểm kê / hủy)</summary>
    public async Task<IActionResult> Lots(int warehouseId, int drugId)
    {
        ViewBag.Warehouse = await _db.Warehouses.FindAsync(warehouseId);
        ViewBag.Drug = await _db.Drugs.FindAsync(drugId);
        ViewBag.Moves = await _db.StockLines.Include(l => l.StockTransaction).Where(l => l.DrugId == drugId && l.StockTransaction!.WarehouseId == warehouseId)
            .OrderByDescending(l => l.StockTransaction!.Date).ThenByDescending(l => l.Id).Take(50).ToListAsync();
        return View(await _db.DrugLots.Where(l => l.WarehouseId == warehouseId && l.DrugId == drugId).OrderBy(l => l.ExpiryDate).ToListAsync());
    }

    /// <summary>Lô cận hạn / hết hạn toàn bệnh viện</summary>
    public async Task<IActionResult> Expiry(int? days)
    {
        var d = days ?? _cfg.NearExpiryDays;
        var limit = DateTime.Today.AddDays(d);
        ViewBag.Days = d;
        return View(await _db.DrugLots.Include(l => l.Drug).Include(l => l.Warehouse).Where(l => l.Quantity > 0 && l.ExpiryDate <= limit).OrderBy(l => l.ExpiryDate).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Adjust(int lotId, decimal counted, string? note)
    {
        var lot = await _db.DrugLots.FindAsync(lotId) ?? throw new BusinessException(L("Không tìm thấy lô."));
        await _pharmacy.AdjustAsync(lotId, counted, note);
        TempData["Success"] = L("Đã điều chỉnh tồn theo kiểm kê.");
        return RedirectToAction(nameof(Lots), new { warehouseId = lot.WarehouseId, drugId = lot.DrugId });
    }

    [HttpPost]
    public async Task<IActionResult> DisposeLot(int lotId, string? note, string? back)
    {
        var lot = await _db.DrugLots.FindAsync(lotId) ?? throw new BusinessException(L("Không tìm thấy lô."));
        await _pharmacy.DisposeAsync(lotId, note);
        TempData["Success"] = L("Đã xuất hủy lô {0}.", lot.LotNo);
        return back == "expiry" ? RedirectToAction(nameof(Expiry)) : RedirectToAction(nameof(Lots), new { warehouseId = lot.WarehouseId, drugId = lot.DrugId });
    }

    private async Task LoadFormListsAsync()
    {
        ViewBag.Drugs = await _db.Drugs.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        ViewBag.Suppliers = await _db.Suppliers.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Warehouses = await _db.Warehouses.Where(w => w.IsActive).OrderBy(w => w.Type).ToListAsync();
    }

    public async Task<IActionResult> Receipt() { await LoadFormListsAsync(); return View(new List<ReceiptLineForm> { new(), new(), new(), new(), new() }); }

    [HttpPost]
    public async Task<IActionResult> Receipt(int warehouseId, int supplierId, string? invoiceNo, string? note, List<ReceiptLineForm> lines)
    {
        try
        {
            var input = lines.Where(l => l.DrugId > 0 && l.Quantity > 0)
                .Select(l => new ReceiptLineInput(l.DrugId, l.LotNo ?? "", l.ExpiryDate ?? DateTime.MinValue, l.Quantity, l.UnitCost)).ToList();
            if (supplierId <= 0) throw new BusinessException(L("Chọn nhà cung cấp."));
            var tx = await _pharmacy.ReceiveAsync(warehouseId, supplierId, invoiceNo, input, note);
            TempData["Success"] = L("Đã nhập kho phiếu {0}.", tx.Number);
            return RedirectToAction(nameof(Transaction), new { id = tx.Id });
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadFormListsAsync();
            ViewBag.Form = new { warehouseId, supplierId, invoiceNo, note };
            while (lines.Count < 5) lines.Add(new ReceiptLineForm());
            return View(lines);
        }
    }

    public async Task<IActionResult> Transfer(int? fromId)
    {
        await LoadFormListsAsync();
        var whs = (List<Warehouse>)ViewBag.Warehouses;
        fromId ??= whs.FirstOrDefault(w => w.Type == WarehouseType.Main)?.Id;
        ViewBag.FromId = fromId;
        ViewBag.Available = fromId.HasValue ? await _pharmacy.OnHandByDrugAsync(fromId.Value) : new Dictionary<int, decimal>();
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Transfer(int fromId, int toId, string? note, List<QtyLineForm> lines)
    {
        var tx = await _pharmacy.TransferAsync(fromId, toId, lines.Select(l => new QtyLineInput(l.DrugId, l.Quantity)).ToList(), note);
        TempData["Success"] = L("Đã chuyển kho – phiếu {0}.", tx.Number);
        return RedirectToAction(nameof(Transaction), new { id = tx.Id });
    }

    public async Task<IActionResult> Transactions([FromServices] PreferenceService prefs, StockTxType? type, int? warehouseId, DateTime? from, DateTime? to, int page = 1)
    {
        var f = (from ?? DateTime.Today.AddDays(-30)).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var query = _db.StockTransactions.Include(x => x.Warehouse).Include(x => x.CounterWarehouse).Include(x => x.Supplier).Include(x => x.CreatedBy)
            .Where(x => x.Date >= f && x.Date < t);
        if (type.HasValue) query = query.Where(x => x.Type == type);
        if (warehouseId.HasValue) query = query.Where(x => x.WarehouseId == warehouseId);
        var total = await query.CountAsync();
        page = Math.Max(1, page);
        var size = await prefs.PageSizeAsync(User.GetUserId(), "stock-tx", 40);
        var items = await query.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        var ids = items.Select(i => i.Id).ToList();
        ViewBag.Values = (await _db.StockLines.Where(l => ids.Contains(l.StockTransactionId)).Select(l => new { l.StockTransactionId, l.Quantity, l.UnitCost }).ToListAsync())
            .GroupBy(x => x.StockTransactionId).ToDictionary(g => g.Key, g => g.Sum(x => Math.Abs(x.Quantity * x.UnitCost)));
        ViewBag.Warehouses = await _db.Warehouses.OrderBy(w => w.Type).ToListAsync();
        ViewBag.Type = type; ViewBag.WarehouseId = warehouseId; ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        return View(new PagedList<StockTransaction>(items, total, page, size));
    }

    public async Task<IActionResult> Transaction(int id)
    {
        var tx = await _db.StockTransactions.Include(x => x.Warehouse).Include(x => x.CounterWarehouse).Include(x => x.Supplier).Include(x => x.CreatedBy)
            .Include(x => x.Prescription).ThenInclude(p => p!.Encounter).ThenInclude(e => e!.Patient)
            .Include(x => x.Lines).ThenInclude(l => l.Drug).FirstOrDefaultAsync(x => x.Id == id);
        return tx == null ? NotFound() : View(tx);
    }
}

public record StockRow(Drug Drug, decimal Valid, decimal Expired, decimal Reserved, DateTime? NearestExpiry, decimal Value);
