using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using HIS.Web.ViewModels;

namespace HIS.Web.Controllers;

/// <summary>Bệnh án điện tử của một hồ sơ (MA_LK): khám ngoại trú và điều trị nội trú</summary>
[Authorize(Roles = AppRoles.MedicalRecord + "," + AppRoles.Receptionist + "," + AppRoles.Cashier + "," + AppRoles.Pharmacist)]
public class EncounterController : Controller
{
    private readonly HisDbContext _db;
    private readonly ClinicalService _clinical;
    private readonly InpatientService _inpatient;
    private readonly PharmacyService _pharmacy;
    private readonly AuditService _audit;
    private readonly RecordService _records;
    private readonly ClinicalAlertService _alerts;
    private readonly HisSettings _cfg;
    public EncounterController(HisDbContext db, ClinicalService clinical, InpatientService inpatient, PharmacyService pharmacy, AuditService audit, IOptions<HisSettings> cfg, RecordService records, ClinicalAlertService alerts)
    { _db = db; _clinical = clinical; _inpatient = inpatient; _pharmacy = pharmacy; _audit = audit; _cfg = cfg.Value; _records = records; _alerts = alerts; }

    private async Task<Encounter> GetAsync(int id) =>
        await _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));

    private IActionResult Back(int id, string? tab = null) => RedirectToAction(nameof(Details), new { id, tab });

    private async Task<EncounterWorkspace> BuildAsync(int id)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).Include(e => e.ExamRoom).Include(e => e.Department).Include(e => e.Doctor)
            .Include(e => e.MainIcd).Include(e => e.ReceivedBy).FirstOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        var ws = new EncounterWorkspace
        {
            Encounter = enc,
            Vitals = await _db.Vitals.Include(v => v.MeasuredBy).Where(v => v.EncounterId == id).OrderByDescending(v => v.MeasuredAt).ToListAsync(),
            Orders = await _db.ServiceOrders.Include(o => o.Doctor).Include(o => o.Items).ThenInclude(i => i.ServiceItem)
                .Include(o => o.Items).ThenInclude(i => i.Results).ThenInclude(r => r.LabParameter)
                .Where(o => o.EncounterId == id).OrderByDescending(o => o.OrderedAt).AsSplitQuery().ToListAsync(),
            Prescriptions = await _db.Prescriptions.Include(p => p.Doctor).Include(p => p.Items).ThenInclude(i => i.Drug)
                .Where(p => p.EncounterId == id).OrderByDescending(p => p.PrescribedAt).ToListAsync(),
            Notes = await _db.TreatmentNotes.Include(n => n.Doctor).Where(n => n.EncounterId == id).OrderByDescending(n => n.NoteAt).ToListAsync(),
            Beds = await _db.BedAssignments.Include(b => b.Bed).ThenInclude(b => b!.Room).Include(b => b.Department).Where(b => b.EncounterId == id).OrderByDescending(b => b.FromAt).ToListAsync(),
            Transfers = await _db.DepartmentTransfers.Include(t => t.FromDepartment).Include(t => t.ToDepartment).Where(t => t.EncounterId == id).OrderBy(t => t.At).ToListAsync(),
            History = await _db.Encounters.Include(e => e.MainIcd).Where(e => e.PatientId == enc.PatientId && e.Id != id && e.Status != EncounterStatus.Cancelled)
                .OrderByDescending(e => e.ReceivedAt).Take(10).ToListAsync(),
        };
        ws.CanEdit = !enc.IsLocked && enc.Status is EncounterStatus.Waiting or EncounterStatus.InExam or EncounterStatus.Admitted && User.InAny(AppRoles.Clinical);
        if (ws.CanEdit)
        {
            ws.Services = await _db.Services.Where(s => s.IsActive && s.Group != ServiceGroup.Exam && s.Group != ServiceGroup.BedDay).OrderBy(s => s.Group).ThenBy(s => s.Name).ToListAsync();
            ws.Drugs = await _db.Drugs.Where(d => d.IsActive && !d.IsSupply).OrderBy(d => d.Name).ToListAsync();
            var wh = await _db.Warehouses.FirstOrDefaultAsync(w => w.IsActive && w.Type == (enc.Type == EncounterType.Inpatient ? WarehouseType.Inpatient : WarehouseType.Outpatient));
            if (wh != null)
            {
                var onHand = await _pharmacy.OnHandByDrugAsync(wh.Id);
                var reserved = (await _db.PrescriptionItems.Where(i => i.Prescription!.WarehouseId == wh.Id && i.Prescription.Status == PrescriptionStatus.Pending)
                    .Select(i => new { i.DrugId, i.Quantity }).ToListAsync()).GroupBy(x => x.DrugId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
                ws.DrugStock = ws.Drugs.ToDictionary(d => d.Id, d => onHand.GetValueOrDefault(d.Id) - reserved.GetValueOrDefault(d.Id));
            }
            ws.InpatientDepartments = await _db.Departments.Where(d => d.HasBeds && d.IsActive).OrderBy(d => d.Name).ToListAsync();
            if (enc.Type == EncounterType.Inpatient)
            {
                var occupied = await _inpatient.OccupiedBedsAsync();
                ws.FreeBeds = (await _db.Beds.Include(b => b.Room).Include(b => b.ServiceItem).Where(b => b.IsActive && b.Room!.DepartmentId == enc.DepartmentId).OrderBy(b => b.Code).ToListAsync())
                    .Where(b => !occupied.ContainsKey(b.Id)).ToList();
            }
        }
        if (enc.Status != EncounterStatus.Cancelled && User.InAny(AppRoles.Clinical + "," + AppRoles.Pharmacist))
            ws.Alerts = await _alerts.ForEncounterAsync(enc, ws.Vitals);
        ws.Signatures = await _records.SignaturesAsync(id);
        var signature = ws.Signatures.FirstOrDefault(s => s.RevokedAt == null);
        if (signature != null) { ws.CanEdit = false; ws.SignatureIntact = await _records.IsIntactAsync(signature); }
        ws.CanSign = signature == null && RecordService.IsFinished(enc) && User.InAny(AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor);
        var charges = await _db.Charges.Where(c => c.EncounterId == id).ToListAsync();
        var payments = await _db.Payments.Where(p => p.EncounterId == id).ToListAsync();
        if (enc.Status != EncounterStatus.Settled) ws.Bill = BillingCalculator.Compute(enc, charges, payments, _cfg);
        return ws;
    }

    public async Task<IActionResult> Details(int id, string? tab)
    {
        var ws = await BuildAsync(id);
        ViewBag.Tab = tab ?? (ws.Encounter.Type == EncounterType.Inpatient ? "treatment" : "exam");
        await _audit.LogAsync("Xem bệnh án", "Encounter", id, ws.Encounter.PatientId, ws.Encounter.Number);
        return View(ws);
    }

    /// <summary>Dấu vân tay của phần khám – chẩn đoán tại thời điểm mở trang</summary>
    public static string ExamStamp(Encounter e) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
        string.Join('\u001f', e.Reason, e.History, e.Examination, e.MainIcdId, e.SecondaryIcds, e.DiagnosisText))));

    // ------------------------------------------------------------ KHÁM
    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Start(int id)
    {
        var enc = await GetAsync(id);
        ClinicalService.EnsureActive(enc);
        await _clinical.StartExamAsync(enc);
        return Back(id);
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Vitals(int id, VitalInput v)
    {
        var enc = await GetAsync(id);
        await _clinical.AddVitalsAsync(enc, new VitalSign
        {
            Pulse = v.Pulse, Temperature = v.Temperature, Systolic = v.Systolic, Diastolic = v.Diastolic, RespiratoryRate = v.RespiratoryRate,
            SpO2 = v.SpO2, Weight = v.Weight, Height = v.Height, OnOxygen = v.OnOxygen, ReducedConsciousness = v.ReducedConsciousness
        });
        TempData["Success"] = L("Đã ghi sinh hiệu.");
        return Back(id, "exam");
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Exam(int id, string? reason, string? history, string? examination, string? mainIcd, string? secondaryIcds, string? diagnosisText, string? stamp)
    {
        var enc = await GetAsync(id);
        ClinicalService.EnsureActive(enc);
        // Phần khám đã đổi kể từ lúc người này mở trang: không ghi đè, giữ lại nội dung đang nhập
        if (stamp != null && stamp != ExamStamp(enc))
        {
            this.Rollback(_db);
            var ws = await BuildAsync(id);
            var saved = ws.Encounter;
            ViewBag.ExamStamp = ExamStamp(saved);
            ViewBag.ExamConflict = new Dictionary<string, string?>
            {
                ["Lý do"] = saved.Reason, ["Bệnh sử"] = saved.History, ["Khám lâm sàng"] = saved.Examination,
                ["Chẩn đoán chính"] = saved.MainIcd == null ? null : saved.MainIcd.Code + " " + saved.MainIcd.Name,
                ["Bệnh kèm"] = saved.SecondaryIcds, ["Chẩn đoán mô tả"] = saved.DiagnosisText,
            };
            saved.Reason = reason; saved.History = history; saved.Examination = examination;
            saved.SecondaryIcds = secondaryIcds; saved.DiagnosisText = diagnosisText;
            ViewBag.MainIcdText = mainIcd;
            ViewBag.Tab = "exam";
            return View(nameof(Details), ws);
        }
        await _clinical.StartExamAsync(enc);
        enc.Reason = reason; enc.History = history; enc.Examination = examination;
        int? icdId = null;
        var code = (mainIcd ?? "").Split(' ', '–', '-')[0].Trim().ToUpper();
        if (code.Length > 0)
            icdId = (await _db.Icds.FirstOrDefaultAsync(i => i.Code == code))?.Id ?? throw new BusinessException(L("Mã ICD-10 \"{0}\" không có trong danh mục.", code));
        await _clinical.SaveDiagnosisAsync(enc, icdId, secondaryIcds, diagnosisText);
        TempData["Success"] = L("Đã lưu thông tin khám và chẩn đoán.");
        return Back(id, "exam");
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Order(int id, int[] serviceIds, string? note)
    {
        var enc = await GetAsync(id);
        var order = await _clinical.OrderServicesAsync(enc, serviceIds, note);
        TempData["Success"] = L("Đã tạo phiếu chỉ định {0} ({1} dịch vụ).", order.Number, order.Items.Count) +
            (enc.Category == PatientCategory.Fee && enc.Type == EncounterType.Outpatient && !enc.IsEmergency ? L(" Hướng dẫn người bệnh đóng tiền tại quầy thu ngân trước khi thực hiện.") : "");
        return Back(id, "orders");
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> CancelOrderItem(int id, int itemId)
    {
        var enc = await GetAsync(id);
        var item = await _db.OrderItems.Include(i => i.ServiceOrder).FirstOrDefaultAsync(i => i.Id == itemId && i.ServiceOrder!.EncounterId == id)
            ?? throw new BusinessException(L("Không tìm thấy chỉ định."));
        await _clinical.CancelOrderItemAsync(item, enc);
        TempData["Success"] = L("Đã hủy chỉ định.");
        return Back(id, "orders");
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Prescribe(int id, List<RxLine> lines, int days, string? note, bool acceptWarnings)
    {
        var enc = await GetAsync(id);
        var input = lines.Where(l => l.DrugId > 0).Select(l => new PrescriptionLineInput(l.DrugId, l.Quantity, l.Dosage)).ToList();
        try
        {
            var rx = await _clinical.PrescribeAsync(enc, input, days, note, acceptWarnings);
            TempData["Success"] = L("Đã kê {0} {1}.", (rx.Type == PrescriptionType.Inpatient ? L("y lệnh thuốc") : L("đơn thuốc")), rx.Number);
            return Back(id, "rx");
        }
        catch (SafetyWarningException ex)
        {
            // Hiển thị lại màn hình với cảnh báo – bác sĩ xác nhận để kê tiếp
            this.Rollback(_db);
            var ws = await BuildAsync(id);
            ws.RxWarnings = ex.Warnings; ws.PendingRx = lines.Where(l => l.DrugId > 0).ToList(); ws.PendingRxDays = days; ws.PendingRxNote = note;
            ViewBag.Tab = "rx";
            return View(nameof(Details), ws);
        }
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> CancelPrescription(int id, int rxId)
    {
        var enc = await GetAsync(id);
        var rx = await _db.Prescriptions.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == rxId && p.EncounterId == id) ?? throw new BusinessException(L("Không tìm thấy đơn thuốc."));
        await _clinical.CancelPrescriptionAsync(rx, enc);
        TempData["Success"] = L("Đã hủy {0}.", rx.Number);
        return Back(id, "rx");
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor)]
    public async Task<IActionResult> Finish(int id, TreatmentResult result, DischargeType dischargeType, string? transferTo, string? conclusion, string? advice)
    {
        var enc = await GetAsync(id);
        await _clinical.FinishExamAsync(enc, result, dischargeType, transferTo, conclusion, advice);
        TempData["Success"] = L("Đã kết thúc khám. Người bệnh đến quầy thu ngân để thanh toán") + (await _db.Prescriptions.AnyAsync(p => p.EncounterId == id && p.Status == PrescriptionStatus.Pending) ? L(" rồi nhận thuốc tại quầy cấp phát.") : ".");
        return Back(id, "exam");
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor)]
    public async Task<IActionResult> Admit(int id, int departmentId, string? reason)
    {
        var enc = await GetAsync(id);
        await _clinical.AdmitAsync(enc, departmentId, reason);
        TempData["Success"] = L("Đã chuyển hồ sơ {0} vào điều trị nội trú. Xếp giường cho người bệnh.", enc.Number);
        return Back(id, "treatment");
    }

    // ------------------------------------------------------------ NỘI TRÚ
    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> AssignBed(int id, int bedId)
    {
        await _inpatient.AssignBedAsync(await GetAsync(id), bedId);
        TempData["Success"] = L("Đã xếp giường.");
        return Back(id, "treatment");
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor)]
    public async Task<IActionResult> Transfer(int id, int departmentId, string? reason)
    {
        await _inpatient.TransferDepartmentAsync(await GetAsync(id), departmentId, reason);
        TempData["Success"] = L("Đã chuyển khoa. Khoa mới xếp giường cho người bệnh.");
        return Back(id, "treatment");
    }

    [HttpPost, Authorize(Roles = AppRoles.Clinical)]
    public async Task<IActionResult> Note(int id, string? progress, string? orders, string? care)
    {
        await _inpatient.AddNoteAsync(await GetAsync(id), progress, orders, care);
        TempData["Success"] = L("Đã ghi phiếu điều trị.");
        return Back(id, "treatment");
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor)]
    public async Task<IActionResult> Discharge(int id, TreatmentResult result, DischargeType dischargeType, string? transferTo, string? treatmentMethod,
        string? condition, string? conclusion, string? advice)
    {
        var enc = await GetAsync(id);
        await _inpatient.DischargeAsync(enc, result, dischargeType, transferTo, treatmentMethod, condition, conclusion, advice);
        TempData["Success"] = L("Đã cho ra viện hồ sơ {0}. Ngày giường đã được tính – người bệnh đến thu ngân quyết toán.", enc.Number);
        return Back(id, "treatment");
    }

    // ------------------------------------------------------------ IN ẤN
    public async Task<IActionResult> PrintOrder(int id)
    {
        var order = await _db.ServiceOrders.Include(o => o.Encounter).ThenInclude(e => e!.Patient).Include(o => o.Encounter).ThenInclude(e => e!.MainIcd)
            .Include(o => o.Doctor).Include(o => o.Department).Include(o => o.Items).ThenInclude(i => i.ServiceItem).ThenInclude(s => s!.Department)
            .FirstOrDefaultAsync(o => o.Id == id);
        return order == null ? NotFound() : View(order);
    }

    public async Task<IActionResult> PrintRx(int id)
    {
        var rx = await _db.Prescriptions.Include(p => p.Encounter).ThenInclude(e => e!.Patient).Include(p => p.Encounter).ThenInclude(e => e!.MainIcd)
            .Include(p => p.Doctor).Include(p => p.Items).ThenInclude(i => i.Drug).FirstOrDefaultAsync(p => p.Id == id);
        return rx == null ? NotFound() : View(rx);
    }

    /// <summary>Giấy ra viện / tóm tắt hồ sơ</summary>
    public async Task<IActionResult> PrintSummary(int id)
    {
        var ws = await BuildAsync(id);
        await _audit.LogAsync("In tóm tắt bệnh án", "Encounter", id, ws.Encounter.PatientId, ws.Encounter.Number);
        return View(ws);
    }

    /// <summary>Bản tóm tắt hồ sơ bệnh án (Mẫu số 03, Phụ lục II, Thông tư 25/2025/TT-BYT)</summary>
    public async Task<IActionResult> PrintRecordSummary(int id)
    {
        var ws = await BuildAsync(id);
        await _audit.LogAsync("In tóm tắt bệnh án", "Encounter", id, ws.Encounter.PatientId, ws.Encounter.Number);
        return View(ws);
    }

    /// <summary>Tìm ICD-10 (gợi ý nhập liệu)</summary>
    public async Task<IActionResult> Icd(string? q)
    {
        var query = _db.Icds.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var p = Search.Pattern(q);
            query = query.Where(i => EF.Functions.ILike(i.Code, q.Trim() + "%") || EF.Functions.ILike(i.Name, p));
        }
        return Json(await query.OrderBy(i => i.Code).Take(30).Select(i => new { i.Code, i.Name }).ToListAsync());
    }
}
