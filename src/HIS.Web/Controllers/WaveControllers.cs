using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Controllers;

/// <summary>Nạp danh mục từ Excel / CSV và giá theo ngày hiệu lực</summary>
[Authorize(Roles = AppRoles.Managers + "," + AppRoles.Pharmacist)]
public class CatalogImportController : Controller
{
    private readonly HisDbContext _db;
    private readonly CatalogImportService _import;
    public CatalogImportController(HisDbContext db, CatalogImportService import) { _db = db; _import = import; }

    /// <summary>Dược sĩ chỉ nạp danh mục thuốc, vật tư</summary>
    private void EnsureAllowed(CatalogKind kind)
    {
        if (!Enum.IsDefined(kind) || (!User.InAny(AppRoles.Managers) && kind != CatalogKind.Drug)) throw new BusinessException(L("Bạn không được nạp danh mục này."));
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Pending = await _db.PriceSchedules.Include(p => p.ServiceItem).Include(p => p.Drug).Include(p => p.CreatedBy)
            .Where(p => p.AppliedAt == null).OrderBy(p => p.EffectiveFrom).Take(200).ToListAsync();
        return View();
    }

    public IActionResult Template(CatalogKind kind)
    {
        var sample = kind switch
        {
            CatalogKind.Service => "XN001,Công thức máu,1,Lần,46200,60000,1,,01/01/2027",
            CatalogKind.Drug => "T001,Paracetamol 500mg,Paracetamol,500mg,Viên,Uống,VD-12345-20,,500,1,100,1000,0,0,",
            CatalogKind.Icd10 => "J00,Viêm mũi họng cấp,Bệnh hệ hô hấp",
            _ => "47.01,Phẫu thuật cắt ruột thừa"
        };
        var text = string.Join(",", CatalogImportService.Columns(kind)) + "\r\n" + sample + "\r\n";
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray(), "text/csv", $"mau-{kind.ToString().ToLower()}.csv");
    }

    [HttpPost, RequestSizeLimit(SheetReader.MaxBytes + 1_000_000)]
    public async Task<IActionResult> Preview(CatalogKind kind, IFormFile? file)
    {
        EnsureAllowed(kind);
        if (file == null || file.Length == 0) throw new BusinessException(L("Chọn tệp .xlsx hoặc .csv."));
        if (file.Length > SheetReader.MaxBytes) throw new BusinessException(L("Tệp quá lớn."));
        List<string[]> sheet;
        try { await using var stream = file.OpenReadStream(); sheet = SheetReader.Read(stream, file.FileName); }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException) { throw new BusinessException(L("Không đọc được tệp. Lưu lại dạng .xlsx hoặc .csv UTF-8.")); }
        var preview = await _import.ProcessAsync(kind, sheet, apply: false);
        ViewBag.Payload = JsonSerializer.Serialize(sheet);
        return View(preview);
    }

    [HttpPost, RequestFormLimits(ValueLengthLimit = 40_000_000, MultipartBodyLengthLimit = 40_000_000), RequestSizeLimit(40_000_000)]
    public async Task<IActionResult> Apply(CatalogKind kind, string payload)
    {
        EnsureAllowed(kind);
        var preview = await _import.ProcessAsync(kind, JsonSerializer.Deserialize<List<string[]>>(payload)!, apply: true);
        await CatalogImportService.ApplyDuePricesAsync(_db, DateTime.Today);
        TempData["Success"] = L("Đã nạp danh mục: thêm {0}, cập nhật {1}.", preview.Added, preview.Updated);
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Ca thu ngân, chốt ca và đối chiếu tiền chuyển khoản</summary>
[Authorize(Roles = AppRoles.Finance)]
public class ShiftController : Controller
{
    private readonly HisDbContext _db;
    private readonly CashShiftService _shifts;
    public ShiftController(HisDbContext db, CashShiftService shifts) { _db = db; _shifts = shifts; }

    public async Task<IActionResult> Index()
    {
        var shift = await _shifts.OpenShiftAsync(User.GetUserId());
        ViewBag.Shift = shift;
        if (shift != null) ViewBag.Totals = await _shifts.TotalsAsync(shift);
        var query = _db.CashShifts.Include(s => s.Cashier).Where(s => s.ClosedAt != null);
        if (!User.InAny(AppRoles.Managers)) { var me = User.GetUserId(); query = query.Where(s => s.CashierId == me); }
        return View((await Grids.Shifts.ApplyAsync(query, HttpContext, 50, x => x.OrderByDescending(s => s.ClosedAt))).Items.ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Open(decimal openingFloat)
    {
        var s = await _shifts.OpenAsync(openingFloat);
        TempData["Success"] = L("Đã mở ca {0}.", s.Number);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Close(decimal countedCash, string? note)
    {
        var s = await _shifts.CloseAsync(countedCash, note);
        TempData["Success"] = L("Đã chốt ca {0}.", s.Number);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Reconcile(bool done = false)
    {
        var query = _db.Payments.Include(p => p.Encounter).ThenInclude(e => e!.Patient).Include(p => p.Cashier)
            .Where(p => !p.IsCancelled && p.Method != PaymentMethod.Cash && (done ? p.ConfirmedAt != null : p.ConfirmedAt == null));
        ViewBag.Done = done;
        return View(await query.OrderByDescending(p => p.PaidAt).Take(300).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(int[] paymentIds)
    {
        var n = await _shifts.ConfirmAsync(paymentIds);
        TempData["Success"] = L("Đã đối chiếu {0} khoản.", n);
        return RedirectToAction(nameof(Reconcile));
    }
}

/// <summary>Biểu mẫu bệnh án. Tham số id luôn là hồ sơ để phân quyền theo khoa áp dụng được.</summary>
[Authorize(Roles = AppRoles.MedicalRecord)]
public class ClinicalFormController : Controller
{
    private readonly HisDbContext _db;
    private readonly ClinicalFormService _forms;
    private readonly AuditService _audit;
    public ClinicalFormController(HisDbContext db, ClinicalFormService forms, AuditService audit) { _db = db; _forms = forms; _audit = audit; }

    private async Task<Encounter> EncounterAsync(int id) =>
        await _db.Encounters.Include(e => e.Patient).Include(e => e.Department).Include(e => e.MainIcd).FirstOrDefaultAsync(e => e.Id == id)
        ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));

    private Task<ClinicalForm?> FormAsync(int encounterId, int formId) =>
        _db.ClinicalForms.Include(f => f.CreatedBy).FirstOrDefaultAsync(f => f.Id == formId && f.EncounterId == encounterId);

    public async Task<IActionResult> Index(int id)
    {
        var enc = await EncounterAsync(id);
        ViewBag.Forms = await _db.ClinicalForms.Include(f => f.CreatedBy).Where(f => f.EncounterId == id).OrderByDescending(f => f.CreatedAt).ToListAsync();
        await _audit.LogAsync("Xem biểu mẫu bệnh án", "Encounter", id, enc.PatientId, enc.Number);
        return View(enc);
    }

    [Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Edit(int id, int formId, string? type)
    {
        var form = formId > 0 ? await FormAsync(id, formId) : null;
        if (formId > 0 && form == null) return NotFound();
        var def = FormCatalog.Find(form?.Type ?? type);
        if (def == null) return NotFound();
        ViewBag.Definition = def; ViewBag.FormId = formId;
        ViewBag.Values = form == null ? new Dictionary<string, string>() : ClinicalFormService.Values(form);
        return View(await EncounterAsync(id));
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Save(int id, int formId, string? type)
    {
        var input = Request.Form.Keys.Where(k => k.StartsWith("f_")).ToDictionary(k => k[2..], k => (string?)Request.Form[k].ToString());
        var form = await _forms.SaveAsync(id, formId, type, input);
        TempData["Success"] = L("Đã lưu {0}.", form.Number);
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Cancel(int id, int formId, string? reason)
    {
        var form = await FormAsync(id, formId) ?? throw new BusinessException(L("Không tìm thấy biểu mẫu."));
        await _forms.CancelAsync(form, reason);
        TempData["Success"] = L("Đã hủy {0}.", form.Number);
        return RedirectToAction(nameof(Index), new { id });
    }

    public async Task<IActionResult> Print(int id, int formId)
    {
        var form = await FormAsync(id, formId);
        if (form == null || form.IsCancelled) return NotFound();
        var enc = await EncounterAsync(id);
        ViewBag.Encounter = enc;
        await _audit.LogAsync("In biểu mẫu bệnh án", "ClinicalForm", form.Id, enc.PatientId, form.Number);
        return View(form);
    }
}

/// <summary>Điều dưỡng: thực hiện y lệnh và vòng tay người bệnh. Tham số id là hồ sơ.</summary>
[Authorize(Roles = AppRoles.Clinical)]
public class NursingController : Controller
{
    private readonly HisDbContext _db;
    private readonly MarService _mar;
    public NursingController(HisDbContext db, MarService mar) { _db = db; _mar = mar; }

    public async Task<IActionResult> Mar(int id)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).Include(e => e.Department).FirstOrDefaultAsync(e => e.Id == id);
        if (enc == null) return NotFound();
        ViewBag.Items = await _db.PrescriptionItems.Include(i => i.Drug).Include(i => i.Prescription)
            .Where(i => i.Prescription!.EncounterId == id && i.Prescription.Type == PrescriptionType.Inpatient && i.Prescription.Status != PrescriptionStatus.Cancelled)
            .OrderByDescending(i => i.Prescription!.PrescribedAt).ToListAsync();
        ViewBag.Log = await _db.Administrations.Include(a => a.Nurse).Include(a => a.PrescriptionItem).ThenInclude(i => i!.Drug)
            .Where(a => a.EncounterId == id).OrderByDescending(a => a.At).ToListAsync();
        return View(enc);
    }

    [HttpPost]
    public async Task<IActionResult> Record(int id, int itemId, decimal quantity, AdministrationStatus status, string? patientCode, string? note)
    {
        await _mar.RecordAsync(id, itemId, quantity, status, patientCode, note);
        TempData["Success"] = L("Đã ghi thực hiện y lệnh.");
        return RedirectToAction(nameof(Mar), new { id });
    }

    public async Task<IActionResult> Wristband(int id)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).Include(e => e.Department).FirstOrDefaultAsync(e => e.Id == id);
        if (enc == null) return NotFound();
        using var qr = new QRCoder.QRCodeGenerator();
        using var data = qr.CreateQrCode(enc.Patient!.Code, QRCoder.QRCodeGenerator.ECCLevel.M);
        ViewBag.Qr = "data:image/png;base64," + Convert.ToBase64String(new QRCoder.PngByteQRCode(data).GetGraphic(6));
        return View(enc);
    }
}

/// <summary>Dự trù, cấp thuốc cho khoa và hoàn trả</summary>
[Authorize(Roles = AppRoles.Clinical + "," + AppRoles.Pharmacist)]
public class RequisitionController : Controller
{
    private readonly HisDbContext _db;
    private readonly RequisitionService _requisitions;
    public RequisitionController(HisDbContext db, RequisitionService requisitions) { _db = db; _requisitions = requisitions; }

    /// <summary>Bác sĩ, điều dưỡng chỉ thấy phiếu của khoa mình</summary>
    private int? OwnDepartment => User.InAny(AppRoles.Pharmacy) ? null : User.GetDepartmentId() ?? 0;

    private void EnsureDepartment(int departmentId)
    {
        if (OwnDepartment is int own && own != departmentId) throw new BusinessException(L("Chỉ thao tác được với phiếu của khoa mình."));
    }

    public async Task<IActionResult> Index()
    {
        var query = _db.Requisitions.Include(r => r.Department).Include(r => r.CreatedBy).Include(r => r.Lines).AsQueryable();
        if (OwnDepartment is int own) query = query.Where(r => r.DepartmentId == own);
        ViewBag.Departments = await _db.Departments.Where(d => d.IsActive && (OwnDepartment == null || d.Id == OwnDepartment)).OrderBy(d => d.Name).ToListAsync();
        ViewBag.Drugs = await _db.Drugs.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        return View(await query.OrderBy(r => r.Status).ThenByDescending(r => r.CreatedAt).Take(200).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Create(int departmentId, int[] drugId, decimal[] quantity, string? note)
    {
        EnsureDepartment(departmentId);
        var r = await _requisitions.CreateAsync(departmentId, drugId.Zip(quantity, (d, q) => (d, q)).ToList(), note);
        TempData["Success"] = L("Đã lập phiếu dự trù {0}.", r.Number);
        return RedirectToAction(nameof(Details), new { id = r.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _db.Requisitions.Include(x => x.Department).Include(x => x.CreatedBy).Include(x => x.HandledBy)
            .Include(x => x.Lines).ThenInclude(l => l.Drug).Include(x => x.StockTransaction).ThenInclude(t => t!.Lines).ThenInclude(l => l.Drug)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null || (OwnDepartment is int own && own != r.DepartmentId)) return NotFound();
        ViewBag.Warehouses = await _db.Warehouses.Where(w => w.IsActive && w.Type != WarehouseType.Outpatient).OrderByDescending(w => w.Type).ToListAsync();
        ViewBag.Returned = r.StockTransactionId == null ? new Dictionary<int, decimal>() : await _requisitions.ReturnedAsync(r.StockTransactionId.Value);
        return View(r);
    }

    [HttpPost, Authorize(Roles = AppRoles.Pharmacy)]
    public async Task<IActionResult> Issue(int id, int warehouseId)
    {
        await _requisitions.IssueAsync(id, warehouseId);
        TempData["Success"] = L("Đã cấp thuốc cho khoa.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = AppRoles.Pharmacy)]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        await _requisitions.RejectAsync(id, reason);
        TempData["Success"] = L("Đã từ chối phiếu dự trù.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Return(int id, int[] lineId, decimal[] quantity)
    {
        var departmentId = await _db.Requisitions.Where(r => r.Id == id).Select(r => r.DepartmentId).FirstOrDefaultAsync();
        EnsureDepartment(departmentId);
        await _requisitions.ReturnAsync(id, lineId.Zip(quantity).ToDictionary(x => x.First, x => x.Second));
        TempData["Success"] = L("Đã nhận hoàn trả.");
        return RedirectToAction(nameof(Details), new { id });
    }
}

public record BalanceRow(Drug Drug, decimal Opening, decimal In, decimal Out, decimal Closing);

/// <summary>Báo cáo dược: nhập – xuất – tồn và sổ thuốc kiểm soát đặc biệt</summary>
[Authorize(Roles = AppRoles.Pharmacy)]
public class PharmacyReportController : Controller
{
    private readonly HisDbContext _db;
    public PharmacyReportController(HisDbContext db) => _db = db;

    public async Task<IActionResult> Balance(int? warehouseId, DateTime? from, DateTime? to)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
        var t = (to ?? DateTime.Today).Date.AddDays(1);
        var warehouses = await _db.Warehouses.OrderBy(w => w.Type).ToListAsync();
        var wh = warehouseId ?? warehouses.FirstOrDefault()?.Id;
        ViewBag.Warehouses = warehouses; ViewBag.WarehouseId = wh; ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        return View(await BalanceAsync(_db, wh ?? 0, f, t));
    }

    /// <summary>Tính lùi từ tồn hiện tại theo biến động phiếu kho, nên đúng cả khi tồn đầu không có phiếu</summary>
    public static async Task<List<BalanceRow>> BalanceAsync(HisDbContext db, int warehouseId, DateTime from, DateTime toExclusive)
    {
        var onHand = (await db.DrugLots.Where(l => l.WarehouseId == warehouseId).Select(l => new { l.DrugId, l.Quantity }).ToListAsync())
            .GroupBy(x => x.DrugId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        var moves = await db.StockLines.Where(l => l.StockTransaction!.WarehouseId == warehouseId && l.StockTransaction.Date >= from)
            .Select(l => new { l.DrugId, l.Quantity, l.StockTransaction!.Date }).ToListAsync();
        var drugs = await db.Drugs.OrderBy(d => d.Name).ToListAsync();
        var rows = new List<BalanceRow>();
        foreach (var d in drugs)
        {
            var own = moves.Where(m => m.DrugId == d.Id).ToList();
            var closing = onHand.GetValueOrDefault(d.Id) - own.Where(m => m.Date >= toExclusive).Sum(m => m.Quantity);
            var period = own.Where(m => m.Date < toExclusive).ToList();
            var received = period.Where(m => m.Quantity > 0).Sum(m => m.Quantity);
            var issued = -period.Where(m => m.Quantity < 0).Sum(m => m.Quantity);
            var opening = closing - received + issued;
            if (opening != 0 || received != 0 || issued != 0) rows.Add(new BalanceRow(d, opening, received, issued, closing));
        }
        return rows;
    }

    public async Task<IActionResult> Controlled(DateTime? from, DateTime? to)
    {
        var f = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
        var t = (to ?? DateTime.Today).Date.AddDays(1);
        ViewBag.From = f; ViewBag.To = t.AddDays(-1);
        ViewBag.Drugs = await _db.Drugs.Where(d => d.IsControlled).OrderBy(d => d.Name).ToListAsync();
        return View(await _db.StockLines.Include(l => l.Drug).Include(l => l.StockTransaction).ThenInclude(x => x!.Warehouse)
            .Include(l => l.StockTransaction).ThenInclude(x => x!.Prescription).ThenInclude(p => p!.Encounter).ThenInclude(e => e!.Patient)
            .Include(l => l.StockTransaction).ThenInclude(x => x!.CreatedBy)
            .Where(l => l.Drug!.IsControlled && l.StockTransaction!.Date >= f && l.StockTransaction.Date < t)
            .OrderBy(l => l.Drug!.Name).ThenBy(l => l.StockTransaction!.Date).ToListAsync());
    }
}

/// <summary>Gộp hồ sơ người bệnh trùng</summary>
[Authorize(Roles = AppRoles.Managers)]
public class PatientMergeController : Controller
{
    private readonly HisDbContext _db;
    private readonly PatientMergeService _merge;
    public PatientMergeController(HisDbContext db, PatientMergeService merge) { _db = db; _merge = merge; }

    public async Task<IActionResult> Index(string? source, string? target)
    {
        async Task<Patient?> Find(string? code) => string.IsNullOrWhiteSpace(code) ? null
            : await _db.Patients.Include(p => p.Encounters).FirstOrDefaultAsync(p => p.Code == code.Trim().ToUpper() && p.MergedIntoId == null);
        ViewBag.Source = await Find(source); ViewBag.Target = await Find(target);
        ViewBag.SourceCode = source; ViewBag.TargetCode = target;
        // Gợi ý: trùng họ tên và ngày sinh
        var live = await _db.Patients.Where(p => p.MergedIntoId == null).Select(p => new { p.Code, p.FullName, p.DateOfBirth }).ToListAsync();
        ViewBag.Suggestions = live.GroupBy(p => (p.FullName.ToUpperInvariant(), p.DateOfBirth.Date)).Where(g => g.Count() > 1).Take(50)
            .Select(g => (g.Key.Item1, g.Key.Item2, g.Select(x => x.Code).OrderBy(x => x).ToList())).ToList();
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Merge(int sourceId, int targetId, string? reason)
    {
        await _merge.MergeAsync(sourceId, targetId, reason);
        TempData["Success"] = L("Đã gộp hồ sơ.");
        return RedirectToAction("Details", "Patients", new { id = targetId });
    }
}

/// <summary>Lưu trữ và mượn trả bệnh án</summary>
[Authorize(Roles = AppRoles.Managers + "," + AppRoles.Insurance)]
public class ArchiveController : Controller
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    public ArchiveController(HisDbContext db, AuditService audit) { _db = db; _audit = audit; }

    public async Task<IActionResult> Index(string? q)
    {
        ViewBag.Waiting = await _db.Encounters.Include(e => e.Patient)
            .Where(e => e.Status == EncounterStatus.Settled && !_db.Archives.Any(a => a.EncounterId == e.Id))
            .OrderByDescending(e => e.Type).ThenBy(e => e.SettledAt).Take(100).ToListAsync();
        var query = _db.Archives.Include(a => a.Encounter).ThenInclude(e => e!.Patient).Include(a => a.Loans).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var p = Search.Pattern(q);
            query = query.Where(a => EF.Functions.ILike(a.Encounter!.Patient!.FullName, p) || a.ArchiveNo == q.Trim() || a.Encounter.Number == q.Trim());
        }
        ViewBag.Q = q;
        return View((await Grids.Archive.ApplyAsync(query.AsSplitQuery(), HttpContext, 50, x => x.OrderByDescending(a => a.ArchivedAt))).Items.ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Store(int encounterId, string? location)
    {
        var enc = await _db.Encounters.FindAsync(encounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (enc.Status != EncounterStatus.Settled) throw new BusinessException(L("Chỉ lưu trữ hồ sơ đã thanh toán xong."));
        if (string.IsNullOrWhiteSpace(location)) throw new BusinessException(L("Nhập vị trí lưu trữ."));
        await _db.LockAsync($"archive:{encounterId}");
        if (await _db.Archives.AnyAsync(a => a.EncounterId == encounterId)) throw new BusinessException(L("Hồ sơ đã được lưu trữ."));
        var now = DateTime.Now;
        var a = new MedicalArchive
        {
            EncounterId = enc.Id, ArchiveNo = await DocNumbers.NextAsync(_db, _db.Archives.Select(x => x.ArchiveNo), "LT", now),
            Location = location.Trim(), ArchivedAt = now, ArchivedById = User.GetUserId()
        };
        _db.Archives.Add(a);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Lưu trữ bệnh án", "Encounter", enc.Id, enc.PatientId, a.ArchiveNo);
        TempData["Success"] = L("Đã lưu trữ, số lưu {0}.", a.ArchiveNo);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Lend(int id, string? borrower, string? purpose, DateTime dueAt)
    {
        await _db.LockAsync($"loan:{id}");
        var a = await _db.Archives.Include(x => x.Loans).Include(x => x.Encounter).FirstOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ lưu."));
        if (a.Loans.Any(l => l.ReturnedAt == null)) throw new BusinessException(L("Bệnh án đang được mượn."));
        if (string.IsNullOrWhiteSpace(borrower) || string.IsNullOrWhiteSpace(purpose)) throw new BusinessException(L("Nhập người mượn và mục đích."));
        if (dueAt.Date < DateTime.Today) throw new BusinessException(L("Hạn trả phải từ hôm nay trở đi."));
        a.Loans.Add(new ArchiveLoan { Borrower = borrower.Trim(), Purpose = purpose.Trim(), BorrowedAt = DateTime.Now, DueAt = dueAt.Date });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Cho mượn bệnh án", "Encounter", a.EncounterId, a.Encounter!.PatientId, $"{a.ArchiveNo} – {borrower.Trim()}");
        TempData["Success"] = L("Đã ghi mượn {0}.", a.ArchiveNo);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Return(int loanId)
    {
        var l = await _db.ArchiveLoans.Include(x => x.MedicalArchive).FirstOrDefaultAsync(x => x.Id == loanId) ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        if (l.ReturnedAt == null) l.ReturnedAt = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Trả bệnh án", "Encounter", l.MedicalArchive!.EncounterId, null, l.MedicalArchive.ArchiveNo);
        TempData["Success"] = L("Đã ghi trả {0}.", l.MedicalArchive.ArchiveNo);
        return RedirectToAction(nameof(Index));
    }
}
