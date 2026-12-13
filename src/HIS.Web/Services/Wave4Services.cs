using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

// ---------------- Tiêm chủng

public record ScreeningInput(string? Vaccine, int DoseNo, string? LotNo, DateTime? ExpiryDate, string? ScreeningNote, bool Eligible);

public class VaccinationService
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly CurrentUser _me;
    public VaccinationService(HisDbContext db, AuditService audit, CurrentUser me) { _db = db; _audit = audit; _me = me; }

    public async Task<Vaccination> ScreenAsync(int patientId, ScreeningInput input)
    {
        var patient = await _db.Patients.FindAsync(patientId);
        if (patient == null || patient.MergedIntoId != null) throw new BusinessException(L("Không tìm thấy người bệnh."));
        var vaccine = (input.Vaccine ?? "").Trim();
        var lot = (input.LotNo ?? "").Trim();
        var note = (input.ScreeningNote ?? "").Trim();
        if (vaccine.Length == 0 || lot.Length == 0 || input.ExpiryDate == null) throw new BusinessException(L("Nhập tên vắc xin, số lô và hạn dùng."));
        if (note.Length == 0) throw new BusinessException(L("Nhập kết quả khám sàng lọc trước tiêm."));
        if (input.DoseNo is < 1 or > 20) throw new BusinessException(L("Số mũi từ 1 đến 20."));
        if (input.ExpiryDate.Value.Date < DateTime.Today) throw new BusinessException(L("Lô vắc xin đã hết hạn."));
        await _db.LockAsync($"vaccine:{patientId}");
        // Một mũi của một vắc xin chỉ được tiêm một lần
        if (await _db.Vaccinations.AnyAsync(v => v.PatientId == patientId && !v.IsCancelled && v.Eligible && v.DoseNo == input.DoseNo && v.Vaccine.ToLower() == vaccine.ToLower()))
            throw new BusinessException(L("Mũi {0} của vắc xin {1} đã được ghi cho người bệnh này.", input.DoseNo, vaccine));
        var row = new Vaccination
        {
            PatientId = patientId, Vaccine = vaccine, DoseNo = input.DoseNo, LotNo = lot, ExpiryDate = input.ExpiryDate.Value.Date,
            ScreeningNote = note, Eligible = input.Eligible, ScreenedAt = DateTime.Now, ScreenedById = _me.Id!.Value
        };
        _db.Vaccinations.Add(row);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Khám sàng lọc tiêm chủng", "Vaccination", row.Id, patientId, $"{vaccine} – {input.DoseNo}");
        return row;
    }

    public async Task GiveAsync(Vaccination v, string? site, DateTime? nextDue)
    {
        if (v.IsCancelled || !v.Eligible) throw new BusinessException(L("Phiếu này không đủ điều kiện tiêm."));
        if (v.GivenAt != null) throw new BusinessException(L("Mũi này đã ghi là đã tiêm."));
        // Khám sàng lọc chỉ có giá trị trong ngày
        if (v.ScreenedAt.Date != DateTime.Today) throw new BusinessException(L("Khám sàng lọc đã quá ngày; hủy phiếu và khám lại."));
        if (v.ExpiryDate < DateTime.Today) throw new BusinessException(L("Lô vắc xin đã hết hạn."));
        if (string.IsNullOrWhiteSpace(site)) throw new BusinessException(L("Nhập vị trí tiêm."));
        if (nextDue != null && nextDue.Value.Date <= DateTime.Today) throw new BusinessException(L("Ngày hẹn mũi sau phải sau hôm nay."));
        v.GivenAt = DateTime.Now; v.GivenById = _me.Id; v.Site = site.Trim(); v.NextDueDate = nextDue?.Date;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ghi đã tiêm vắc xin", "Vaccination", v.Id, v.PatientId, $"{v.Vaccine} – {v.DoseNo}");
    }

    public async Task ReactionAsync(Vaccination v, string? reaction)
    {
        if (v.GivenAt == null) throw new BusinessException(L("Chỉ ghi phản ứng cho mũi đã tiêm."));
        if (string.IsNullOrWhiteSpace(reaction)) throw new BusinessException(L("Nhập phản ứng sau tiêm."));
        v.Reaction = reaction.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ghi phản ứng sau tiêm", "Vaccination", v.Id, v.PatientId, v.Vaccine);
    }

    public async Task CancelAsync(Vaccination v, string? reason)
    {
        if (v.IsCancelled) throw new BusinessException(L("Phiếu đã hủy."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy."));
        v.IsCancelled = true; v.CancelReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy phiếu tiêm chủng", "Vaccination", v.Id, v.PatientId, v.CancelReason);
    }

    /// <summary>Mũi hẹn đến hạn trong khoảng ngày tới mà chưa có mũi sau</summary>
    public async Task<List<Vaccination>> DueAsync(DateTime today, int days = 14)
    {
        var until = today.AddDays(days);
        var rows = await _db.Vaccinations.Include(v => v.Patient)
            .Where(v => !v.IsCancelled && v.GivenAt != null && v.NextDueDate != null && v.NextDueDate <= until
                        && !_db.Vaccinations.Any(n => n.PatientId == v.PatientId && !n.IsCancelled && n.GivenAt != null && n.Vaccine == v.Vaccine && n.DoseNo > v.DoseNo))
            .OrderBy(v => v.NextDueDate).Take(200).ToListAsync();
        return rows;
    }
}

// ---------------- Truyền máu

public static class BloodRules
{
    public static string Name(BloodGroup g) => g switch
    {
        BloodGroup.APos => "A+", BloodGroup.ANeg => "A-", BloodGroup.BPos => "B+", BloodGroup.BNeg => "B-",
        BloodGroup.ABPos => "AB+", BloodGroup.ABNeg => "AB-", BloodGroup.OPos => "O+", _ => "O-"
    };

    public static BloodGroup? Parse(string? name) =>
        Enum.GetValues<BloodGroup>().Cast<BloodGroup?>().FirstOrDefault(g => Name(g!.Value) == (name ?? "").Trim().ToUpperInvariant());

    private static bool HasA(BloodGroup g) => g is BloodGroup.APos or BloodGroup.ANeg or BloodGroup.ABPos or BloodGroup.ABNeg;
    private static bool HasB(BloodGroup g) => g is BloodGroup.BPos or BloodGroup.BNeg or BloodGroup.ABPos or BloodGroup.ABNeg;
    private static bool RhPositive(BloodGroup g) => g is BloodGroup.APos or BloodGroup.BPos or BloodGroup.ABPos or BloodGroup.OPos;

    /// <summary>
    /// Hòa hợp ABO/Rh giữa đơn vị máu và người nhận. Máu toàn phần: cùng nhóm ABO. Hồng cầu: người cho không có
    /// kháng nguyên người nhận thiếu. Huyết tương, tiểu cầu: ngược lại. Người Rh âm không nhận chế phẩm Rh dương
    /// có hồng cầu hoặc tiểu cầu. Đây là kiểm tra an toàn tối thiểu, không thay cho phản ứng hòa hợp.
    /// </summary>
    public static bool Compatible(BloodComponent component, BloodGroup donor, BloodGroup recipient)
    {
        var abo = component switch
        {
            BloodComponent.Whole => HasA(donor) == HasA(recipient) && HasB(donor) == HasB(recipient),
            BloodComponent.RedCells => (!HasA(donor) || HasA(recipient)) && (!HasB(donor) || HasB(recipient)),
            _ => (!HasA(recipient) || HasA(donor)) && (!HasB(recipient) || HasB(donor))
        };
        var rh = component == BloodComponent.Plasma || RhPositive(recipient) || !RhPositive(donor);
        return abo && rh;
    }

    /// <summary>Chế phẩm có hồng cầu bắt buộc có phản ứng hòa hợp trước khi phát</summary>
    public static bool NeedsCrossmatch(BloodComponent c) => c is BloodComponent.Whole or BloodComponent.RedCells;
}

public class BloodService
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly CurrentUser _me;
    public BloodService(HisDbContext db, AuditService audit, CurrentUser me) { _db = db; _audit = audit; _me = me; }

    public async Task<BloodUnit> ReceiveAsync(string? code, BloodComponent component, BloodGroup group, int volumeMl, DateTime? expiry, string? source)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0 || expiry == null) throw new BusinessException(L("Nhập mã túi máu và hạn dùng."));
        if (volumeMl is < 20 or > 1000) throw new BusinessException(L("Thể tích từ 20 đến 1000 ml."));
        if (expiry.Value.Date < DateTime.Today) throw new BusinessException(L("Túi máu đã hết hạn."));
        await _db.LockAsync("blood:" + code);
        if (await _db.BloodUnits.AnyAsync(u => u.Code == code)) throw new BusinessException(L("Mã túi máu {0} đã có.", code));
        var unit = new BloodUnit { Code = code, Component = component, Group = group, VolumeMl = volumeMl, ExpiryDate = expiry.Value.Date, Source = source?.Trim(), ReceivedAt = DateTime.Now };
        _db.BloodUnits.Add(unit);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Nhập túi máu", "BloodUnit", unit.Id, null, $"{code} {BloodRules.Name(group)}");
        return unit;
    }

    public async Task DiscardAsync(BloodUnit unit, string? reason)
    {
        if (unit.Status != BloodUnitStatus.InStock) throw new BusinessException(L("Chỉ hủy bỏ được túi máu còn trong kho."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy."));
        unit.Status = BloodUnitStatus.Discarded; unit.DiscardReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy bỏ túi máu", "BloodUnit", unit.Id, null, $"{unit.Code} – {unit.DiscardReason}");
    }

    public async Task SetGroupAsync(Patient patient, BloodGroup group)
    {
        // Đổi nhóm máu đã ghi là việc bất thường: luôn lưu vết giá trị cũ
        var old = patient.BloodGroup;
        if (old == group) return;
        patient.BloodGroup = group;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ghi nhóm máu", "Patient", patient.Id, patient.Id, $"{(old == null ? "—" : BloodRules.Name(old.Value))} → {BloodRules.Name(group)}");
    }

    public async Task<Transfusion> IssueAsync(Encounter enc, int unitId, string? crossmatch, bool compatible)
    {
        ClinicalService.EnsureActive(enc);
        var patient = enc.Patient ?? await _db.Patients.FindAsync(enc.PatientId) ?? throw new BusinessException(L("Không tìm thấy người bệnh."));
        if (patient.BloodGroup == null) throw new BusinessException(L("Ghi nhóm máu của người bệnh trước khi phát máu."));
        await _db.LockAsync($"blood-unit:{unitId}");
        var unit = await _db.BloodUnits.FirstOrDefaultAsync(u => u.Id == unitId) ?? throw new BusinessException(L("Không tìm thấy túi máu."));
        if (unit.Status != BloodUnitStatus.InStock) throw new BusinessException(L("Túi máu không còn trong kho."));
        if (unit.ExpiryDate < DateTime.Today) throw new BusinessException(L("Túi máu đã hết hạn."));
        if (!BloodRules.Compatible(unit.Component, unit.Group, patient.BloodGroup.Value))
            throw new BusinessException(L("Không hòa hợp: túi máu {0} không truyền được cho người bệnh nhóm {1}.", BloodRules.Name(unit.Group), BloodRules.Name(patient.BloodGroup.Value)));
        if (BloodRules.NeedsCrossmatch(unit.Component) && (string.IsNullOrWhiteSpace(crossmatch) || !compatible))
            throw new BusinessException(L("Chế phẩm có hồng cầu phải có kết quả phản ứng hòa hợp đạt."));
        unit.Status = BloodUnitStatus.Issued;
        var row = new Transfusion
        {
            EncounterId = enc.Id, BloodUnitId = unit.Id, Crossmatch = crossmatch?.Trim(), CrossmatchCompatible = compatible,
            IssuedAt = DateTime.Now, IssuedById = _me.Id!.Value
        };
        _db.Transfusions.Add(row);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Phát máu", "Transfusion", row.Id, enc.PatientId, unit.Code);
        return row;
    }

    public async Task StartAsync(Transfusion t, int checkerId)
    {
        if (t.StartedAt != null) throw new BusinessException(L("Đã ghi bắt đầu truyền."));
        if (checkerId == _me.Id) throw new BusinessException(L("Người đối chiếu thứ hai phải khác người ghi."));
        if (!await _db.Users.AnyAsync(u => u.Id == checkerId && u.IsActive && (u.Role == AppRoles.Doctor || u.Role == AppRoles.Nurse)))
            throw new BusinessException(L("Chọn bác sĩ hoặc điều dưỡng đối chiếu."));
        t.StartedAt = DateTime.Now; t.NurseId = _me.Id; t.CheckerId = checkerId;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Bắt đầu truyền máu", "Transfusion", t.Id, t.Encounter?.PatientId);
    }

    public async Task FinishAsync(Transfusion t, string? reaction)
    {
        if (t.StartedAt == null) throw new BusinessException(L("Chưa bắt đầu truyền."));
        if (t.EndedAt != null) throw new BusinessException(L("Đã ghi kết thúc truyền."));
        t.EndedAt = DateTime.Now;
        t.Reaction = string.IsNullOrWhiteSpace(reaction) ? null : reaction.Trim();
        var unit = await _db.BloodUnits.FirstAsync(u => u.Id == t.BloodUnitId);
        unit.Status = BloodUnitStatus.Transfused;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Kết thúc truyền máu", "Transfusion", t.Id, t.Encounter?.PatientId, t.Reaction);
    }
}

// ---------------- Quản lý kháng sinh

public record AntibioticUsage(string Drug, int Tier, int Courses, int Patients, int DaysOfTherapy, decimal Quantity, string Unit);

public class AntibioticService
{
    /// <summary>Phải được duyệt trước khi cấp phát</summary>
    public const int Restricted = 1;
    /// <summary>Theo dõi, giám sát sử dụng</summary>
    public const int Monitored = 2;

    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly CurrentUser _me;
    public AntibioticService(HisDbContext db, AuditService audit, CurrentUser me) { _db = db; _audit = audit; _me = me; }

    public async Task ReviewAsync(int requestId, bool approve, string? note)
    {
        await _db.LockAsync($"antibiotic:{requestId}");
        var r = await _db.AntibioticRequests.Include(x => x.Drug).Include(x => x.Prescription!).ThenInclude(p => p.Encounter)
            .FirstOrDefaultAsync(x => x.Id == requestId) ?? throw new BusinessException(L("Không tìm thấy yêu cầu."));
        if (r.Status != AntibioticStatus.Pending) throw new BusinessException(L("Yêu cầu đã được xử lý."));
        if (r.Prescription!.DoctorId == _me.Id) throw new BusinessException(L("Người kê đơn không tự duyệt đơn của mình."));
        if (!approve && string.IsNullOrWhiteSpace(note)) throw new BusinessException(L("Nhập lý do từ chối."));
        r.Status = approve ? AntibioticStatus.Approved : AntibioticStatus.Rejected;
        r.ReviewedById = _me.Id; r.ReviewedAt = DateTime.Now; r.ReviewNote = note?.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync(approve ? "Duyệt kháng sinh" : "Từ chối kháng sinh", "AntibioticRequest", r.Id, r.Prescription.Encounter?.PatientId, $"{r.Prescription.Number} – {r.Drug!.Name}");
    }

    /// <summary>Số ngày điều trị (DOT): mỗi người bệnh, mỗi thuốc, mỗi ngày có dùng tính một</summary>
    public async Task<List<AntibioticUsage>> UsageAsync(DateTime from, DateTime to)
    {
        var until = to.Date.AddDays(1);
        var rows = await _db.PrescriptionItems
            .Where(i => i.Drug!.AntibioticTier > 0 && i.Prescription!.Status != PrescriptionStatus.Cancelled
                        && i.Prescription.PrescribedAt >= from.Date && i.Prescription.PrescribedAt < until)
            .Select(i => new { i.DrugId, i.Drug!.Name, i.Drug.Unit, i.Drug.AntibioticTier, i.Quantity, i.Prescription!.PrescribedAt, i.Prescription.Days, i.Prescription.Encounter!.PatientId })
            .ToListAsync();
        return rows.GroupBy(x => x.DrugId).Select(g => new AntibioticUsage(
                g.First().Name, g.First().AntibioticTier, g.Count(), g.Select(x => x.PatientId).Distinct().Count(),
                g.SelectMany(x => Enumerable.Range(0, Math.Max(1, x.Days)).Select(d => (x.PatientId, x.PrescribedAt.Date.AddDays(d)))).Distinct().Count(),
                g.Sum(x => x.Quantity), g.First().Unit))
            .OrderByDescending(u => u.DaysOfTherapy).ThenBy(u => u.Drug).ToList();
    }
}

// ---------------- Thiết bị

public class EquipmentService
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly CurrentUser _me;
    public EquipmentService(HisDbContext db, AuditService audit, CurrentUser me) { _db = db; _audit = audit; _me = me; }

    public async Task LogAsync(Equipment e, EquipmentEventKind kind, DateTime? date, string? note, decimal cost)
    {
        if (e.Status == EquipmentStatus.Retired) throw new BusinessException(L("Thiết bị đã thanh lý."));
        var day = (date ?? DateTime.Today).Date;
        if (day > DateTime.Today) throw new BusinessException(L("Ngày thực hiện không được ở tương lai."));
        if (cost < 0) throw new BusinessException(L("Chi phí không được âm."));
        if (kind is EquipmentEventKind.Breakdown or EquipmentEventKind.Retirement && string.IsNullOrWhiteSpace(note))
            throw new BusinessException(L("Nhập nội dung."));
        switch (kind)
        {
            case EquipmentEventKind.Maintenance when e.MaintenanceMonths > 0: e.NextMaintenance = day.AddMonths(e.MaintenanceMonths); break;
            case EquipmentEventKind.Maintenance: e.NextMaintenance = null; break;
            case EquipmentEventKind.Calibration when e.CalibrationMonths > 0: e.NextCalibration = day.AddMonths(e.CalibrationMonths); break;
            case EquipmentEventKind.Calibration: e.NextCalibration = null; break;
            case EquipmentEventKind.Breakdown: e.Status = EquipmentStatus.Broken; break;
            case EquipmentEventKind.Repaired: e.Status = EquipmentStatus.InUse; break;
            case EquipmentEventKind.Retirement: e.Status = EquipmentStatus.Retired; break;
        }
        _db.EquipmentLogs.Add(new EquipmentLog { EquipmentId = e.Id, Kind = kind, Date = day, Note = note?.Trim(), Cost = cost, CreatedById = _me.Id!.Value });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ghi nhật ký thiết bị", "Equipment", e.Id, null, $"{e.Code} – {kind}");
    }

    /// <summary>Thiết bị còn dùng có hạn bảo dưỡng hoặc hiệu chuẩn đến trong số ngày tới (gồm quá hạn)</summary>
    public static IQueryable<Equipment> Due(HisDbContext db, DateTime today, int days)
    {
        var until = today.Date.AddDays(days);
        return db.Equipments.Where(e => e.Status != EquipmentStatus.Retired && (e.NextMaintenance <= until || e.NextCalibration <= until));
    }
}
