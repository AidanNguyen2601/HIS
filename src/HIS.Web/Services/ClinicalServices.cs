using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

// =====================================================================
//  GHI NHẬN CHI PHÍ
// =====================================================================
public class ChargeService
{
    private readonly HisDbContext _db;
    public ChargeService(HisDbContext db) => _db = db;

    public static void EnsureEditable(Encounter enc)
    {
        if (enc.IsLocked) throw new BusinessException(L("Hồ sơ {0} đã thanh toán / khóa, không thể thay đổi chi phí.", enc.Number));
    }

    public Charge AddService(Encounter enc, ServiceItem s, decimal qty, int? departmentId, int? doctorId, int? orderItemId, DateTime at, int? bedId = null)
    {
        EnsureEditable(enc);
        var covered = enc.Category == PatientCategory.Bhyt && s.IsBhyt;
        var c = new Charge
        {
            EncounterId = enc.Id, Source = s.Group == ServiceGroup.BedDay ? ChargeSource.Bed : ChargeSource.Service, ServiceItemId = s.Id,
            Name = s.Name, Unit = s.Unit, XmlGroup = (int)s.Group, Quantity = qty,
            UnitPrice = covered ? s.BhytPrice : s.FeePrice, BhytUnitPrice = covered ? s.BhytPrice : 0, IsBhytCovered = covered, BhytRatePct = 100,
            DepartmentId = departmentId, DoctorId = doctorId, ServiceOrderItemId = orderItemId, BedId = bedId, OrderedAt = at
        };
        _db.Charges.Add(c);
        return c;
    }

    /// <summary>Vật tư y tế: MA_NHOM 10</summary>
    public Charge AddSupply(Encounter enc, Drug d, decimal qty, int? departmentId, int? doctorId, int stockTransactionId, DateTime at)
    {
        var c = AddDrug(enc, d, qty, departmentId, doctorId, null, at);
        c.Source = ChargeSource.Supply; c.XmlGroup = 10; c.StockTransactionId = stockTransactionId;
        return c;
    }

    public Charge AddDrug(Encounter enc, Drug d, decimal qty, int? departmentId, int? doctorId, int? prescriptionItemId, DateTime at)
    {
        EnsureEditable(enc);
        var covered = enc.Category == PatientCategory.Bhyt && d.IsBhyt;
        var c = new Charge
        {
            EncounterId = enc.Id, Source = ChargeSource.Drug, DrugId = d.Id, Unit = d.Unit, XmlGroup = 4,
            Name = string.IsNullOrEmpty(d.Strength) || d.Name.Contains(d.Strength) ? d.Name : $"{d.Name} {d.Strength}",
            Quantity = qty, UnitPrice = d.Price, BhytUnitPrice = covered ? d.Price : 0, IsBhytCovered = covered, BhytRatePct = covered ? d.BhytRatePct : 0,
            DepartmentId = departmentId, DoctorId = doctorId, PrescriptionItemId = prescriptionItemId, OrderedAt = at
        };
        _db.Charges.Add(c);
        return c;
    }
}

// =====================================================================
//  TIẾP ĐÓN
// =====================================================================
public record ReceptionInput(PatientCategory Category, string? CardNo, string? CardFacility, DateTime? CardFrom, DateTime? CardTo,
    bool IsRightRoute, string? ReferralFrom, bool IsEmergency, int ExamRoomId, int ExamServiceId, string? Reason);

public class ReceptionService
{
    private readonly HisDbContext _db;
    private readonly ChargeService _charges;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public ReceptionService(HisDbContext db, ChargeService charges, CurrentUser me, AuditService audit) { _db = db; _charges = charges; _me = me; _audit = audit; }

    public async Task<Patient> SavePatientAsync(Patient form)
    {
        if (form.DateOfBirth.Date > DateTime.Today) throw new BusinessException(L("Ngày sinh không được sau ngày hiện tại."));
        if (!string.IsNullOrWhiteSpace(form.IdentityNo))
        {
            var id = form.IdentityNo.Trim();
            await _db.LockAsync("cccd:" + id);
            if (await _db.Patients.AnyAsync(p => p.IdentityNo == id && p.Id != form.Id))
                throw new BusinessException(L("Số CCCD {0} đã có trong hồ sơ bệnh nhân khác. Hãy tìm và dùng hồ sơ cũ.", id));
        }
        Patient p;
        if (form.Id == 0)
        {
            p = new Patient { Code = await DocNumbers.NextPatientAsync(_db, DateTime.Today), CreatedAt = DateTime.Now };
            _db.Patients.Add(p);
        }
        else p = await _db.Patients.FindAsync(form.Id) ?? throw new BusinessException(L("Không tìm thấy bệnh nhân."));
        p.FullName = form.FullName.Trim().ToUpper();
        p.DateOfBirth = form.DateOfBirth.Date; p.Gender = form.Gender;
        p.IdentityNo = string.IsNullOrWhiteSpace(form.IdentityNo) ? null : form.IdentityNo.Trim();
        p.Phone = form.Phone; p.Address = form.Address; p.Ethnicity = EthnicGroups.Canonical(form.Ethnicity);
        p.Nationality = string.IsNullOrWhiteSpace(form.Nationality) ? EthnicGroups.Vietnam : form.Nationality.Trim();
        p.Occupation = form.Occupation; p.Allergies = form.Allergies; p.RelativeName = form.RelativeName; p.RelativePhone = form.RelativePhone;
        await _db.SaveChangesAsync();
        return p;
    }

    public async Task<Encounter> ReceiveAsync(Patient p, ReceptionInput input)
    {
        await _db.LockAsync($"patient:{p.Id}");
        if (await _db.Encounters.AnyAsync(e => e.PatientId == p.Id && (e.Status == EncounterStatus.Waiting || e.Status == EncounterStatus.InExam || e.Status == EncounterStatus.Admitted)))
            throw new BusinessException(L("Bệnh nhân {0} đang có lượt khám / điều trị chưa kết thúc.", p.FullName));
        var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == input.ExamRoomId && r.Type == RoomType.Clinic && r.IsActive)
            ?? throw new BusinessException(L("Chọn phòng khám."));
        var service = await _db.Services.FirstOrDefaultAsync(s => s.Id == input.ExamServiceId && s.Group == ServiceGroup.Exam && s.IsActive)
            ?? throw new BusinessException(L("Chọn dịch vụ khám."));
        var now = DateTime.Now;
        var enc = new Encounter
        {
            Number = await DocNumbers.NextEncounterAsync(_db, now), PatientId = p.Id, Type = EncounterType.Outpatient, Category = input.Category,
            IsEmergency = input.IsEmergency, Status = EncounterStatus.Waiting, ReceivedAt = now, ReceivedById = _me.Id,
            ExamRoomId = room.Id, DepartmentId = room.DepartmentId, Reason = input.Reason
        };
        if (input.Category == PatientCategory.Bhyt)
        {
            var card = (input.CardNo ?? "").Trim().ToUpper();
            if (!BhytCard.IsValidFormat(card)) throw new BusinessException(L("Số thẻ BHYT không đúng định dạng (15 ký tự: 2 chữ + 13 số, ký tự thứ 3 là mức hưởng 1–5)."));
            if (input.CardTo == null || input.CardTo.Value.Date < now.Date) throw new BusinessException(L("Thẻ BHYT đã hết hạn sử dụng – chuyển sang đối tượng thu phí."));
            if (input.CardFrom != null && input.CardFrom.Value.Date > now.Date) throw new BusinessException(L("Thẻ BHYT chưa đến thời hạn sử dụng."));
            if (string.IsNullOrWhiteSpace(input.CardFacility)) throw new BusinessException(L("Nhập mã nơi đăng ký KCB ban đầu."));
            enc.CardNo = card; enc.CardFacility = input.CardFacility.Trim(); enc.CardFrom = input.CardFrom; enc.CardTo = input.CardTo;
            enc.BenefitPct = BhytCard.BenefitPct(card); enc.IsRightRoute = input.IsRightRoute || input.IsEmergency; enc.ReferralFrom = input.ReferralFrom;
            p.InsuranceCardNo = card; p.InsuranceFacility = enc.CardFacility; p.InsuranceFrom = input.CardFrom; p.InsuranceTo = input.CardTo;
        }
        var today = now.Date;
        var maxQueue = await _db.Encounters.Where(e => e.ExamRoomId == room.Id && e.ReceivedAt >= today).Select(e => e.QueueNo).ToListAsync();
        enc.QueueNo = maxQueue.DefaultIfEmpty(0).Max() + 1;
        _db.Encounters.Add(enc);
        await _db.SaveChangesAsync();
        _charges.AddService(enc, service, 1, room.DepartmentId, null, null, now);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Tiếp đón", "Encounter", enc.Id, p.Id, $"{enc.Number} – {room.Name} – STT {enc.QueueNo} – {enc.Category.GetVietnameseName()}");
        return enc;
    }

    public async Task CancelAsync(Encounter enc, string reason)
    {
        if (enc.Status != EncounterStatus.Waiting) throw new BusinessException(L("Chỉ hủy được lượt tiếp đón đang chờ khám."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy."));
        if (await _db.Payments.AnyAsync(p => p.EncounterId == enc.Id && !p.IsCancelled)) throw new BusinessException(L("Lượt khám đã có phiếu thu, cần hủy phiếu thu trước."));
        foreach (var c in await _db.Charges.Where(c => c.EncounterId == enc.Id).ToListAsync()) c.IsCancelled = true;
        enc.Status = EncounterStatus.Cancelled; enc.Conclusion = "Hủy tiếp đón: " + reason.Trim(); enc.EndedAt = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy tiếp đón", "Encounter", enc.Id, enc.PatientId, reason);
    }
}

// =====================================================================
//  KHÁM BỆNH / ĐIỀU TRỊ
// =====================================================================
public record PrescriptionLineInput(int DrugId, decimal Quantity, string? Dosage);

public class ClinicalService
{
    private readonly HisDbContext _db;
    private readonly ChargeService _charges;
    private readonly CurrentUser _me;
    private readonly PharmacyService _pharmacy;
    private readonly AuditService _audit;
    public ClinicalService(HisDbContext db, ChargeService charges, CurrentUser me, PharmacyService pharmacy, AuditService audit)
    { _db = db; _charges = charges; _me = me; _pharmacy = pharmacy; _audit = audit; }

    public static void EnsureActive(Encounter enc)
    {
        if (enc.Status is not (EncounterStatus.Waiting or EncounterStatus.InExam or EncounterStatus.Admitted))
            throw new BusinessException(L("Hồ sơ {0} đã kết thúc khám / ra viện, không thể chỉ định thêm.", enc.Number));
    }

    public async Task StartExamAsync(Encounter enc)
    {
        if (enc.Status == EncounterStatus.Waiting)
        {
            enc.Status = EncounterStatus.InExam; enc.ExamStartedAt = DateTime.Now; enc.DoctorId ??= _me.Id;
            await _db.SaveChangesAsync();
        }
    }

    public async Task AddVitalsAsync(Encounter enc, VitalSign v)
    {
        if (enc.IsLocked) throw new BusinessException(L("Hồ sơ đã khóa."));
        if (v.Pulse == null && v.Temperature == null && v.Systolic == null && v.Weight == null && v.SpO2 == null && v.RespiratoryRate == null)
            throw new BusinessException(L("Nhập ít nhất một chỉ số sinh hiệu."));
        if (v.Systolic.HasValue != v.Diastolic.HasValue) throw new BusinessException(L("Nhập đủ huyết áp tâm thu và tâm trương."));
        v.Id = 0; v.EncounterId = enc.Id; v.MeasuredAt = DateTime.Now; v.MeasuredById = _me.Id;
        _db.Vitals.Add(v);
        await _db.SaveChangesAsync();
    }

    public async Task<ServiceOrder> OrderServicesAsync(Encounter enc, IReadOnlyCollection<int> serviceIds, string? note)
    {
        EnsureActive(enc);
        if (!serviceIds.Any()) throw new BusinessException(L("Chọn ít nhất một dịch vụ."));
        await StartExamAsync(enc);
        var services = await _db.Services.Where(s => serviceIds.Contains(s.Id) && s.IsActive && s.Group != ServiceGroup.Exam && s.Group != ServiceGroup.BedDay).ToListAsync();
        if (services.Count != serviceIds.Distinct().Count()) throw new BusinessException(L("Có dịch vụ không hợp lệ hoặc đã ngừng áp dụng."));
        var today = DateTime.Today;
        var dup = await _db.OrderItems.Where(i => i.ServiceOrder!.EncounterId == enc.Id && serviceIds.Contains(i.ServiceItemId) && i.Status != OrderItemStatus.Cancelled && i.ServiceOrder.OrderedAt >= today)
            .Select(i => i.ServiceItem!.Name).ToListAsync();
        if (dup.Any() && enc.Type == EncounterType.Outpatient) throw new BusinessException(L("Đã chỉ định trong ngày: ") + string.Join(", ", dup.Distinct()) + ".");
        var now = DateTime.Now;
        var order = new ServiceOrder
        {
            Number = await DocNumbers.NextAsync(_db, _db.ServiceOrders.Select(o => o.Number), "CD", now), EncounterId = enc.Id, OrderedAt = now,
            DoctorId = _me.Id, DepartmentId = enc.DepartmentId, Note = note
        };
        foreach (var s in services) order.Items.Add(new ServiceOrderItem { ServiceItemId = s.Id, Quantity = 1 });
        _db.ServiceOrders.Add(order);
        await _db.SaveChangesAsync();
        foreach (var item in order.Items)
            _charges.AddService(enc, services.First(s => s.Id == item.ServiceItemId), item.Quantity, enc.DepartmentId, _me.Id, item.Id, now);
        await _db.SaveChangesAsync();
        return order;
    }

    public async Task CancelOrderItemAsync(ServiceOrderItem item, Encounter enc)
    {
        ChargeService.EnsureEditable(enc);
        if (item.Status != OrderItemStatus.Ordered) throw new BusinessException(L("Dịch vụ đã thực hiện, không hủy được."));
        var charge = await _db.Charges.FirstOrDefaultAsync(c => c.ServiceOrderItemId == item.Id);
        if (charge?.PrepaymentId != null) throw new BusinessException(L("Dịch vụ đã thu tiền trước – hủy phiếu thu tại thu ngân trước khi hủy chỉ định."));
        item.Status = OrderItemStatus.Cancelled;
        if (charge != null) charge.IsCancelled = true;
        await _db.SaveChangesAsync();
    }

    /// <summary>Kiểm tra dị ứng, tương tác thuốc, trùng hoạt chất. Trả về danh sách cảnh báo (rỗng = an toàn).</summary>
    public async Task<List<string>> CheckSafetyAsync(Encounter enc, IReadOnlyCollection<int> drugIds)
    {
        var warnings = new List<string>();
        var drugs = await _db.Drugs.Where(d => drugIds.Contains(d.Id)).ToListAsync();
        var patient = await _db.Patients.FindAsync(enc.PatientId);
        var allergy = (patient?.Allergies ?? "").ToLowerInvariant();
        foreach (var d in drugs)
            foreach (var ing in Ingredients(d))
                if (allergy.Length > 0 && allergy.Contains(ing))
                    warnings.Add(L("⚠ DỊ ỨNG: bệnh nhân có tiền sử dị ứng liên quan \"{0}\" – thuốc {1}.", ing, d.Name));
        // Thuốc đang dùng trong đợt điều trị (đơn chưa hủy) + thuốc mới
        var current = await _db.PrescriptionItems.Where(i => i.Prescription!.EncounterId == enc.Id && i.Prescription.Status != PrescriptionStatus.Cancelled)
            .Select(i => i.Drug!).ToListAsync();
        var all = drugs.Concat(current).DistinctBy(d => d.Id).ToList();
        foreach (var g in drugs.SelectMany(d => Ingredients(d).Select(i => (i, d))).GroupBy(x => x.i).Where(g => g.Count() > 1))
            warnings.Add(L("Trùng hoạt chất {0}: {1}.", g.Key, string.Join(", ", g.Select(x => x.d.Name))));
        var rules = await _db.DrugInteractions.ToListAsync();
        foreach (var r in rules)
        {
            var a = r.IngredientA.ToLowerInvariant(); var b = r.IngredientB.ToLowerInvariant();
            var da = all.FirstOrDefault(d => Ingredients(d).Contains(a)); var db2 = all.FirstOrDefault(d => Ingredients(d).Contains(b));
            if (da != null && db2 != null && da.Id != db2.Id && (drugs.Contains(da) || drugs.Contains(db2)))
                warnings.Add(L("Tương tác {0}: {1} + {2} – {3}", r.Severity.GetDisplayName().ToLower(), da.Name, db2.Name, r.Description));
        }
        if (patient != null)
        {
            var pregnant = await new ClinicalAlertService(_db).IsPregnantAsync(enc, patient);
            warnings.AddRange(ClinicalDecision.Population(drugs, patient.Age, pregnant).Select(a => $"{a.Title}: {a.Detail}"));
        }
        if (patient != null && await new ClinicalAlertService(_db).LatestEgfrAsync(patient) is { } kidney)
            warnings.AddRange(ClinicalDecision.Renal(drugs, kidney.Egfr).Select(a => $"{a.Title}: {a.Detail}"));
        return warnings.Distinct().ToList();
    }

    private static IEnumerable<string> Ingredients(Drug d) =>
        d.ActiveIngredient.ToLowerInvariant().Split(new[] { '+', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public async Task<Prescription> PrescribeAsync(Encounter enc, IReadOnlyCollection<PrescriptionLineInput> lines, int days, string? note, bool acceptWarnings)
    {
        EnsureActive(enc);
        var items = lines.Where(l => l.Quantity > 0).GroupBy(l => l.DrugId).Select(g => new PrescriptionLineInput(g.Key, g.Sum(x => x.Quantity), g.First().Dosage)).ToList();
        if (!items.Any()) throw new BusinessException(L("Nhập ít nhất một thuốc với số lượng lớn hơn 0."));
        if (items.Any(i => string.IsNullOrWhiteSpace(i.Dosage))) throw new BusinessException(L("Nhập cách dùng cho từng thuốc."));
        if (days <= 0 || days > 90) throw new BusinessException(L("Số ngày dùng thuốc từ 1 đến 90."));
        await StartExamAsync(enc);
        var type = enc.Type == EncounterType.Inpatient ? PrescriptionType.Inpatient : PrescriptionType.Outpatient;
        var wh = await _db.Warehouses.FirstOrDefaultAsync(w => w.IsActive && w.Type == (type == PrescriptionType.Inpatient ? WarehouseType.Inpatient : WarehouseType.Outpatient))
            ?? throw new BusinessException(L("Chưa cấu hình kho cấp phát."));
        var ids = items.Select(i => i.DrugId).ToList();
        var drugs = await _db.Drugs.Where(d => ids.Contains(d.Id) && d.IsActive && !d.IsSupply).ToDictionaryAsync(d => d.Id);
        if (drugs.Count != ids.Count) throw new BusinessException(L("Có thuốc không hợp lệ hoặc đã ngừng sử dụng."));
        var restricted = drugs.Values.Where(d => d.AntibioticTier == AntibioticService.Restricted).ToList();
        if (restricted.Count > 0 && string.IsNullOrWhiteSpace(note))
            throw new BusinessException(L("Kháng sinh cần duyệt ({0}): ghi chỉ định vào ô ghi chú của đơn.", string.Join(", ", restricted.Select(d => d.Name))));
        if (restricted.Count > 0 && note!.Length > 1000) throw new BusinessException(L("Chỉ định dùng kháng sinh dài quá 1000 ký tự."));
        await _db.LockAsync($"stock:{wh.Id}");
        // Tồn khả dụng = tồn lô còn hạn − đơn đã kê chưa cấp phát
        var lack = new List<string>();
        foreach (var i in items)
        {
            var avail = await _pharmacy.AvailableAsync(wh.Id, i.DrugId);
            if (avail < i.Quantity) lack.Add(L("{0} (còn {1} {2})", drugs[i.DrugId].Name, avail.ToQty(), drugs[i.DrugId].Unit));
        }
        if (lack.Any()) throw new BusinessException(L("{0} không đủ thuốc: ", wh.Name) + string.Join("; ", lack) + ".");
        if (!acceptWarnings)
        {
            var warnings = await CheckSafetyAsync(enc, ids);
            if (warnings.Any()) throw new SafetyWarningException(warnings);
        }
        var now = DateTime.Now;
        var rx = new Prescription
        {
            Number = await DocNumbers.NextAsync(_db, _db.Prescriptions.Select(p => p.Number), type == PrescriptionType.Inpatient ? "YL" : "DT", now),
            EncounterId = enc.Id, Type = type, PrescribedAt = now, DoctorId = _me.Id, DepartmentId = enc.DepartmentId, WarehouseId = wh.Id,
            Days = type == PrescriptionType.Inpatient ? 1 : days, Note = note
        };
        foreach (var i in items) rx.Items.Add(new PrescriptionItem { DrugId = i.DrugId, Quantity = i.Quantity, Dosage = i.Dosage!.Trim(), UnitPrice = drugs[i.DrugId].Price });
        _db.Prescriptions.Add(rx);
        await _db.SaveChangesAsync();
        // Đợt dùng đã được duyệt trong 7 ngày thì y lệnh tiếp theo không phải xin duyệt lại
        var since = now.AddDays(-7);
        foreach (var d in restricted)
            if (!await _db.AntibioticRequests.AnyAsync(r => r.DrugId == d.Id && r.Prescription!.EncounterId == enc.Id && r.Status == AntibioticStatus.Approved && r.ReviewedAt >= since))
                _db.AntibioticRequests.Add(new AntibioticRequest { PrescriptionId = rx.Id, DrugId = d.Id, Indication = note!.Trim(), RequestedAt = now });
        foreach (var it in rx.Items) _charges.AddDrug(enc, drugs[it.DrugId], it.Quantity, enc.DepartmentId, _me.Id, it.Id, now);
        await _db.SaveChangesAsync();
        if (acceptWarnings) await _audit.LogAsync("Kê đơn bỏ qua cảnh báo", "Prescription", rx.Id, enc.PatientId, rx.Number);
        return rx;
    }

    public async Task CancelPrescriptionAsync(Prescription rx, Encounter enc)
    {
        ChargeService.EnsureEditable(enc);
        if (rx.Status != PrescriptionStatus.Pending) throw new BusinessException(L("Đơn đã cấp phát, không hủy được."));
        rx.Status = PrescriptionStatus.Cancelled;
        var itemIds = rx.Items.Select(i => i.Id).ToList();
        foreach (var c in await _db.Charges.Where(c => c.PrescriptionItemId != null && itemIds.Contains(c.PrescriptionItemId.Value)).ToListAsync())
        {
            if (c.PrepaymentId != null) throw new BusinessException(L("Đơn thuốc đã thu tiền trước – hủy phiếu thu trước."));
            c.IsCancelled = true;
        }
        await _db.SaveChangesAsync();
    }

    public async Task SaveDiagnosisAsync(Encounter enc, int? mainIcdId, string? secondary, string? diagnosisText)
    {
        if (enc.IsLocked) throw new BusinessException(L("Hồ sơ đã khóa."));
        enc.MainIcdId = mainIcdId;
        enc.SecondaryIcds = NormalizeIcds(secondary);
        enc.DiagnosisText = diagnosisText;
        if (enc.SecondaryIcds != null)
        {
            var codes = enc.SecondaryIcds.Split(';');
            var known = await _db.Icds.Where(i => codes.Contains(i.Code)).Select(i => i.Code).ToListAsync();
            var unknown = codes.Except(known).ToList();
            if (unknown.Any()) throw new BusinessException(L("Mã ICD-10 không có trong danh mục: ") + string.Join(", ", unknown));
        }
        await _db.SaveChangesAsync();
    }

    public static string? NormalizeIcds(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var parts = s.ToUpper().Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        return parts.Any() ? string.Join(";", parts) : null;
    }

    /// <summary>Kết thúc khám ngoại trú: cấp toa về / chuyển tuyến</summary>
    public async Task FinishExamAsync(Encounter enc, TreatmentResult result, DischargeType discharge, string? transferTo, string? conclusion, string? advice)
    {
        if (enc.Type != EncounterType.Outpatient || enc.Status is not (EncounterStatus.InExam or EncounterStatus.Waiting))
            throw new BusinessException(L("Lượt khám không ở trạng thái đang khám."));
        if (enc.MainIcdId == null) throw new BusinessException(L("Nhập chẩn đoán chính (ICD-10) trước khi kết thúc khám."));
        if (discharge is DischargeType.Transfer or DischargeType.TransferByRequest && string.IsNullOrWhiteSpace(transferTo))
            throw new BusinessException(L("Nhập nơi chuyển đến."));
        var pending = await _db.OrderItems.CountAsync(i => i.ServiceOrder!.EncounterId == enc.Id && (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress));
        if (pending > 0) throw new BusinessException(L("Còn {0} chỉ định cận lâm sàng chưa có kết quả. Chờ kết quả hoặc hủy chỉ định trước khi kết thúc khám.", pending));
        enc.Result = result; enc.DischargeType = discharge; enc.TransferTo = transferTo; enc.Conclusion = conclusion; enc.Advice = advice;
        enc.DoctorId ??= _me.Id; enc.EndedAt = DateTime.Now; enc.Status = EncounterStatus.ExamDone;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Kết thúc khám", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} – {discharge.GetVietnameseName()}");
    }

    /// <summary>Chỉ định nhập viện: chuyển hồ sơ sang điều trị nội trú tại khoa (giữ nguyên MA_LK)</summary>
    public async Task AdmitAsync(Encounter enc, int departmentId, string? reason)
    {
        if (enc.Type != EncounterType.Outpatient || enc.Status is not (EncounterStatus.InExam or EncounterStatus.Waiting))
            throw new BusinessException(L("Chỉ nhập viện từ lượt khám đang khám."));
        if (enc.MainIcdId == null) throw new BusinessException(L("Nhập chẩn đoán vào viện (ICD-10) trước khi nhập viện."));
        var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == departmentId && d.HasBeds && d.IsActive) ?? throw new BusinessException(L("Chọn khoa điều trị nội trú."));
        if (enc.Category == PatientCategory.Bhyt && enc.CardTo < DateTime.Today) throw new BusinessException(L("Thẻ BHYT đã hết hạn."));
        enc.Type = EncounterType.Inpatient; enc.Status = EncounterStatus.Admitted; enc.AdmittedAt = DateTime.Now; enc.DepartmentId = dept.Id;
        enc.DoctorId ??= _me.Id;
        if (!string.IsNullOrWhiteSpace(reason)) enc.Reason = string.IsNullOrWhiteSpace(enc.Reason) ? reason : enc.Reason + " – " + reason;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Nhập viện", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} → {dept.Name}");
    }
}

/// <summary>Cảnh báo an toàn khi kê đơn: bác sĩ cần xác nhận để tiếp tục</summary>
public class SafetyWarningException : BusinessException
{
    public List<string> Warnings { get; }
    public SafetyWarningException(List<string> warnings) : base(L("Cảnh báo an toàn thuốc: ") + string.Join(" ", warnings)) => Warnings = warnings;
}

// =====================================================================
//  CẬN LÂM SÀNG
// =====================================================================
public class ParaclinicalService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    public ParaclinicalService(HisDbContext db, CurrentUser me) { _db = db; _me = me; }

    /// <summary>Người bệnh thu phí ngoại trú phải đóng tiền trước khi thực hiện cận lâm sàng</summary>
    public async Task EnsurePaidAsync(ServiceOrderItem item, Encounter enc)
    {
        if (enc.Category == PatientCategory.Fee && enc.Type == EncounterType.Outpatient && !enc.IsEmergency)
        {
            var charge = await _db.Charges.FirstOrDefaultAsync(c => c.ServiceOrderItemId == item.Id && !c.IsCancelled);
            if (charge != null && charge.PrepaymentId == null)
                throw new BusinessException(L("Người bệnh thu phí chưa đóng tiền dịch vụ này. Hướng dẫn người bệnh ra quầy thu ngân."));
        }
    }

    public async Task StartAsync(ServiceOrderItem item, Encounter enc)
    {
        if (item.Status != OrderItemStatus.Ordered) throw new BusinessException(L("Chỉ định không ở trạng thái chờ thực hiện."));
        if (enc.Status == EncounterStatus.Cancelled) throw new BusinessException(L("Hồ sơ đã hủy."));
        await EnsurePaidAsync(item, enc);
        item.Status = OrderItemStatus.InProgress; item.StartedAt = DateTime.Now; item.PerformedById = _me.Id;
        await _db.SaveChangesAsync();
    }

    public static string? Flag(LabParameter p, string value)
    {
        if (decimal.TryParse(value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v))
        {
            if (p.RefHigh.HasValue && v > p.RefHigh) return "H";
            if (p.RefLow.HasValue && v < p.RefLow) return "L";
            return null;
        }
        if (!string.IsNullOrEmpty(p.RefText) && !string.Equals(value.Trim(), p.RefText.Trim(), StringComparison.OrdinalIgnoreCase)) return "A";
        return null;
    }

    public async Task SaveLabAsync(ServiceOrderItem item, Encounter enc, IReadOnlyDictionary<int, string?> values, string? conclusion, bool approve)
    {
        if (item.Status is OrderItemStatus.Cancelled) throw new BusinessException(L("Chỉ định đã hủy."));
        if (item.Status == OrderItemStatus.Completed && item.ApprovedById != null) throw new BusinessException(L("Kết quả đã duyệt, không sửa được."));
        if (item.Status == OrderItemStatus.Ordered) await StartAsync(item, enc);
        var parameters = await _db.LabParameters.Where(p => p.ServiceItemId == item.ServiceItemId).ToListAsync();
        var existing = await _db.LabResults.Where(r => r.ServiceOrderItemId == item.Id).ToListAsync();
        foreach (var p in parameters)
        {
            var v = values.TryGetValue(p.Id, out var x) ? x?.Trim() : null;
            var r = existing.FirstOrDefault(e => e.LabParameterId == p.Id);
            if (string.IsNullOrEmpty(v)) { if (r != null) _db.LabResults.Remove(r); continue; }
            if (r == null) { r = new LabResult { ServiceOrderItemId = item.Id, LabParameterId = p.Id }; _db.LabResults.Add(r); }
            r.Value = v; r.Flag = Flag(p, v);
        }
        item.Conclusion = conclusion;
        if (approve)
        {
            var filled = parameters.Count(p => values.TryGetValue(p.Id, out var x) && !string.IsNullOrWhiteSpace(x));
            if (filled < parameters.Count) throw new BusinessException(L("Còn {0} chỉ số chưa nhập kết quả.", parameters.Count - filled));
            item.Status = OrderItemStatus.Completed; item.ResultAt = DateTime.Now; item.ApprovedById = _me.Id;
        }
        await _db.SaveChangesAsync();
    }

    public async Task SaveImagingAsync(ServiceOrderItem item, Encounter enc, string? resultText, string? conclusion, bool approve)
    {
        if (item.Status is OrderItemStatus.Cancelled) throw new BusinessException(L("Chỉ định đã hủy."));
        if (item.Status == OrderItemStatus.Completed && item.ApprovedById != null) throw new BusinessException(L("Kết quả đã duyệt, không sửa được."));
        if (item.Status == OrderItemStatus.Ordered) await StartAsync(item, enc);
        item.ResultText = resultText; item.Conclusion = conclusion;
        if (approve)
        {
            if (string.IsNullOrWhiteSpace(resultText) || string.IsNullOrWhiteSpace(conclusion)) throw new BusinessException(L("Nhập mô tả và kết luận trước khi duyệt."));
            item.Status = OrderItemStatus.Completed; item.ResultAt = DateTime.Now; item.ApprovedById = _me.Id;
        }
        await _db.SaveChangesAsync();
    }
}
