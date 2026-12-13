using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>
/// Điều trị nội trú: xếp giường, chuyển khoa, phiếu điều trị, ra viện (tính ngày giường).
/// </summary>
public class InpatientService
{
    private readonly HisDbContext _db;
    private readonly ChargeService _charges;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public InpatientService(HisDbContext db, ChargeService charges, CurrentUser me, AuditService audit)
    { _db = db; _charges = charges; _me = me; _audit = audit; }

    private static void EnsureAdmitted(Encounter enc)
    {
        if (enc.Type != EncounterType.Inpatient || enc.Status != EncounterStatus.Admitted)
            throw new BusinessException(L("Hồ sơ {0} không ở trạng thái đang điều trị nội trú.", enc.Number));
    }

    /// <summary>Giường đang có người nằm (Id giường → Id hồ sơ)</summary>
    public async Task<Dictionary<int, int>> OccupiedBedsAsync() =>
        (await _db.BedAssignments.Where(a => a.ToAt == null).Select(a => new { a.BedId, a.EncounterId }).ToListAsync())
        .GroupBy(a => a.BedId).ToDictionary(g => g.Key, g => g.First().EncounterId);

    public async Task AssignBedAsync(Encounter enc, int bedId)
    {
        EnsureAdmitted(enc);
        await _db.LockAsync("beds");
        var bed = await _db.Beds.Include(b => b.Room).FirstOrDefaultAsync(b => b.Id == bedId && b.IsActive)
            ?? throw new BusinessException(L("Không tìm thấy giường."));
        if (bed.Room!.DepartmentId != enc.DepartmentId) throw new BusinessException(L("Giường không thuộc khoa người bệnh đang điều trị."));
        var current = await _db.BedAssignments.FirstOrDefaultAsync(a => a.EncounterId == enc.Id && a.ToAt == null);
        if (current?.BedId == bedId) throw new BusinessException(L("Người bệnh đang nằm giường này."));
        if (await _db.BedAssignments.AnyAsync(a => a.BedId == bedId && a.ToAt == null))
            throw new BusinessException(L("Giường {0} đang có người bệnh khác.", bed.Code));
        var now = DateTime.Now;
        if (current != null) current.ToAt = now;
        _db.BedAssignments.Add(new BedAssignment { EncounterId = enc.Id, BedId = bed.Id, DepartmentId = enc.DepartmentId!.Value, FromAt = now });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Xếp giường", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} → giường {bed.Code}");
    }

    public async Task TransferDepartmentAsync(Encounter enc, int toDepartmentId, string? reason)
    {
        EnsureAdmitted(enc);
        if (toDepartmentId == enc.DepartmentId) throw new BusinessException(L("Khoa chuyển đến phải khác khoa hiện tại."));
        var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == toDepartmentId && d.HasBeds && d.IsActive)
            ?? throw new BusinessException(L("Chọn khoa điều trị nội trú."));
        var now = DateTime.Now;
        var current = await _db.BedAssignments.FirstOrDefaultAsync(a => a.EncounterId == enc.Id && a.ToAt == null);
        if (current != null) current.ToAt = now;
        _db.DepartmentTransfers.Add(new DepartmentTransfer
        {
            EncounterId = enc.Id, FromDepartmentId = enc.DepartmentId!.Value, ToDepartmentId = dept.Id, At = now, ById = _me.Id, Reason = reason
        });
        enc.DepartmentId = dept.Id;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Chuyển khoa", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} → {dept.Name}");
    }

    public async Task AddNoteAsync(Encounter enc, string? progress, string? orders, string? care)
    {
        EnsureAdmitted(enc);
        if (string.IsNullOrWhiteSpace(progress)) throw new BusinessException(L("Nhập diễn biến bệnh."));
        _db.TreatmentNotes.Add(new TreatmentNote { EncounterId = enc.Id, NoteAt = DateTime.Now, DoctorId = _me.Id, Progress = progress.Trim(), Orders = orders, Care = care });
        await _db.SaveChangesAsync();
    }

    /// <summary>
    /// Phân bổ ngày giường: mỗi ngày lịch từ ngày vào viện đến ngày ra viện tính cho giường người bệnh nằm cuối ngày đó
    /// (số ngày = ngày ra − ngày vào + 1, ra viện trong ngày tính 1 ngày). Cần đối chiếu quy định tính ngày giường hiện hành của BV.
    /// </summary>
    public static Dictionary<int, int> AllocateBedDays(DateTime admittedAt, DateTime dischargedAt, IReadOnlyCollection<BedAssignment> assignments)
    {
        var result = new Dictionary<int, int>();
        if (!assignments.Any()) return result;
        for (var d = admittedAt.Date; d <= dischargedAt.Date; d = d.AddDays(1))
        {
            var endOfDay = d.AddDays(1);
            var a = assignments.Where(x => x.FromAt < endOfDay && (x.ToAt == null || x.ToAt.Value.Date >= d))
                .OrderByDescending(x => x.FromAt).FirstOrDefault()
                ?? assignments.OrderBy(x => x.FromAt).First();
            result[a.BedId] = result.GetValueOrDefault(a.BedId) + 1;
        }
        return result;
    }

    public async Task DischargeAsync(Encounter enc, TreatmentResult result, DischargeType type, string? transferTo,
        string? treatmentMethod, string? condition, string? conclusion, string? advice)
    {
        EnsureAdmitted(enc);
        if (enc.MainIcdId == null) throw new BusinessException(L("Nhập chẩn đoán ra viện (ICD-10) trước khi cho ra viện."));
        if (type is DischargeType.Transfer or DischargeType.TransferByRequest && string.IsNullOrWhiteSpace(transferTo))
            throw new BusinessException(L("Nhập nơi chuyển đến."));
        if (string.IsNullOrWhiteSpace(treatmentMethod)) throw new BusinessException(L("Nhập phương pháp điều trị."));
        var pendingCls = await _db.OrderItems.CountAsync(i => i.ServiceOrder!.EncounterId == enc.Id && (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress));
        if (pendingCls > 0) throw new BusinessException(L("Còn {0} chỉ định cận lâm sàng chưa có kết quả.", pendingCls));
        var pendingRx = await _db.Prescriptions.CountAsync(p => p.EncounterId == enc.Id && p.Status == PrescriptionStatus.Pending);
        if (pendingRx > 0) throw new BusinessException(L("Còn {0} y lệnh thuốc chưa cấp phát – cấp phát hoặc hủy trước khi ra viện.", pendingRx));
        var assignments = await _db.BedAssignments.Where(a => a.EncounterId == enc.Id).ToListAsync();
        if (!assignments.Any()) throw new BusinessException(L("Người bệnh chưa được xếp giường – không tính được ngày giường."));

        var now = DateTime.Now;
        foreach (var a in assignments.Where(a => a.ToAt == null)) a.ToAt = now;
        var days = AllocateBedDays(enc.AdmittedAt ?? enc.ReceivedAt, now, assignments);
        var beds = await _db.Beds.Include(b => b.ServiceItem).Include(b => b.Room).Where(b => days.Keys.Contains(b.Id)).ToListAsync();
        foreach (var (bedId, qty) in days)
        {
            var bed = beds.First(b => b.Id == bedId);
            var deptId = assignments.Where(a => a.BedId == bedId).OrderByDescending(a => a.FromAt).First().DepartmentId;
            var c = _charges.AddService(enc, bed.ServiceItem!, qty, deptId, enc.DoctorId, null, now, bed.Id);
            c.Name = $"{bed.ServiceItem!.Name} (giường {bed.Code})";
        }
        enc.Result = result; enc.DischargeType = type; enc.TransferTo = transferTo; enc.TreatmentMethod = treatmentMethod;
        enc.DischargeCondition = condition; enc.Conclusion = conclusion; enc.Advice = advice;
        enc.EndedAt = now; enc.Status = EncounterStatus.Discharged;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ra viện", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} – {type.GetVietnameseName()} – {days.Values.Sum()} ngày giường");
    }
}
