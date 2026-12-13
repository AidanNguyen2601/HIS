using static HIS.Web.Infrastructure.Lang;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Data;

/// <summary>Trường chuyên môn của bệnh án: dùng chung cho nội dung ký và cho việc khóa sau khi ký</summary>
public static class ClinicalRecord
{
    public static readonly IReadOnlyDictionary<Type, string[]> Fields = new Dictionary<Type, string[]>
    {
        [typeof(Encounter)] = new[] { "Type", "DoctorId", "Reason", "History", "Examination", "ExamStartedAt", "MainIcdId", "SecondaryIcds", "DiagnosisText",
            "Conclusion", "Advice", "Result", "DischargeType", "TransferTo", "EndedAt", "AdmittedAt", "TreatmentMethod", "DischargeCondition" },
        [typeof(VitalSign)] = new[] { "MeasuredAt", "Pulse", "Temperature", "Systolic", "Diastolic", "RespiratoryRate", "SpO2", "Weight", "Height", "MeasuredById", "OnOxygen", "ReducedConsciousness" },
        [typeof(ServiceOrder)] = new[] { "OrderedAt", "DoctorId", "Note" },
        [typeof(ServiceOrderItem)] = new[] { "ServiceItemId", "Quantity", "ResultText", "Conclusion", "ResultAt", "PerformedById", "ApprovedById", "Note" },
        [typeof(LabResult)] = new[] { "LabParameterId", "Value", "Flag" },
        [typeof(Prescription)] = new[] { "Type", "PrescribedAt", "DoctorId", "Days", "Note" },
        [typeof(PrescriptionItem)] = new[] { "DrugId", "Quantity", "Dosage" },
        [typeof(TreatmentNote)] = new[] { "NoteAt", "DoctorId", "Progress", "Orders", "Care" },
        [typeof(BedAssignment)] = new[] { "BedId", "DepartmentId", "FromAt", "ToAt" },
        [typeof(DepartmentTransfer)] = new[] { "FromDepartmentId", "ToDepartmentId", "At", "Reason" },
        [typeof(Surgery)] = new[] { "OperatingRoomId", "ScheduledAt", "DurationMinutes", "AnesthesiaMethod", "PreDiagnosis", "PostDiagnosis", "Report", "Complications", "StartedAt", "EndedAt" },
        [typeof(SurgeryMember)] = new[] { "UserId", "Role" },
        [typeof(ClinicalForm)] = new[] { "Type", "DataJson", "IsCancelled" },
        [typeof(MedicationAdministration)] = new[] { "PrescriptionItemId", "At", "Quantity", "Status", "Note", "NurseId" },
    };

    /// <summary>Trường đúng/sai thêm sau: chỉ đưa vào nội dung ký khi có giá trị "đúng", để chữ ký cũ vẫn khớp</summary>
    public static readonly IReadOnlySet<string> OptionalFlags = new HashSet<string> { "OnOxygen", "ReducedConsciousness" };

    /// <summary>Trạng thái "Đã hủy" (OrderItemStatus, PrescriptionStatus đều = 9)</summary>
    public const int CancelledStatus = 9;
}

public record FieldChange(string Field, string Old, string New);

public partial class HisDbContext
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["FullName"] = "Họ tên", ["DateOfBirth"] = "Ngày sinh", ["Gender"] = "Giới tính", ["IdentityNo"] = "Số CCCD", ["Phone"] = "Điện thoại",
        ["Address"] = "Địa chỉ", ["Allergies"] = "Tiền sử dị ứng", ["Reason"] = "Lý do", ["History"] = "Bệnh sử", ["Examination"] = "Khám lâm sàng",
        ["MainIcdId"] = "Bệnh chính (mã nội bộ)", ["SecondaryIcds"] = "Bệnh kèm theo", ["DiagnosisText"] = "Chẩn đoán", ["Conclusion"] = "Kết luận",
        ["Advice"] = "Lời dặn", ["Status"] = "Trạng thái", ["Value"] = "Kết quả", ["Flag"] = "Cờ", ["ResultText"] = "Mô tả kết quả",
        ["Progress"] = "Diễn biến", ["Orders"] = "Y lệnh", ["Care"] = "Chăm sóc", ["Quantity"] = "Số lượng", ["Dosage"] = "Cách dùng", ["Report"] = "Tường trình", ["PostDiagnosis"] = "Chẩn đoán sau mổ", ["ScheduledAt"] = "Giờ mổ", ["OnOxygen"] = "Thở oxy", ["DataJson"] = "Nội dung biểu mẫu", ["IsCancelled"] = "Đã hủy", ["ReducedConsciousness"] = "Giảm ý thức"
    };

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        await TrackRecordChangesAsync(ct);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        TrackRecordChangesAsync(default).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>Chặn sửa bệnh án đã ký và ghi lịch sử sửa / xóa, cùng một lần lưu với dữ liệu</summary>
    private async Task TrackRecordChangesAsync(CancellationToken ct)
    {
        var entries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                        && (e.Entity is Patient || ClinicalRecord.Fields.ContainsKey(e.Metadata.ClrType)))
            .ToList();
        var signed = new Dictionary<int, bool>();
        foreach (var entry in entries)
        {
            var modified = entry.State == EntityState.Modified
                ? entry.Properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList()
                : new List<PropertyEntry>();
            if (entry.State == EntityState.Modified && modified.Count == 0) continue;

            var encounterId = await EncounterIdOfAsync(entry.Entity, ct);
            var clinical = entry.State != EntityState.Modified || modified.Any(p => IsClinicalChange(entry.Metadata.ClrType, p));
            if (encounterId > 0 && clinical)
            {
                if (!signed.TryGetValue(encounterId.Value, out var isSigned))
                    signed[encounterId.Value] = isSigned = await EncounterSignatures.AnyAsync(s => s.EncounterId == encounterId && s.RevokedAt == null, ct);
                if (isSigned) throw new BusinessException("Bệnh án đã ký xác nhận nên bị khóa. Hủy chữ ký trước khi sửa nội dung chuyên môn.");
            }

            if (entry.State == EntityState.Added) continue;
            var fields = entry.State == EntityState.Deleted
                ? entry.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsConcurrencyToken && p.OriginalValue != null).Select(p => new FieldChange(Label(p), Format(p.OriginalValue), "")).ToList()
                : modified.Select(p => new FieldChange(Label(p), Format(p.OriginalValue), Format(p.CurrentValue))).ToList();
            RecordChanges.Add(new RecordChange
            {
                At = DateTime.Now, UserId = _me?.Id, Username = _me?.Username, Entity = entry.Metadata.ClrType.Name,
                EntityId = (int)entry.Property("Id").CurrentValue!, EncounterId = encounterId,
                PatientId = entry.Entity is Patient p0 ? p0.Id : entry.Entity is Encounter enc ? enc.PatientId : null,
                Action = entry.State == EntityState.Deleted ? "Xóa" : "Sửa",
                Changes = JsonSerializer.Serialize(fields)
            });
        }
    }

    private static bool IsClinicalChange(Type type, PropertyEntry p)
    {
        if (ClinicalRecord.Fields.TryGetValue(type, out var names) && names.Contains(p.Metadata.Name)) return true;
        // Đổi trạng thái chỉ tính là sửa bệnh án khi hủy / khôi phục (cấp phát thuốc sau khi ký vẫn được)
        return p.Metadata.Name == "Status" && (type == typeof(ServiceOrderItem) || type == typeof(Prescription) || type == typeof(Surgery))
               && (Convert.ToInt32(p.OriginalValue) == ClinicalRecord.CancelledStatus || Convert.ToInt32(p.CurrentValue) == ClinicalRecord.CancelledStatus);
    }

    private async Task<int?> EncounterIdOfAsync(object entity, CancellationToken ct) => entity switch
    {
        Encounter x => x.Id,
        VitalSign x => x.EncounterId,
        ServiceOrder x => x.EncounterId,
        Prescription x => x.EncounterId,
        TreatmentNote x => x.EncounterId,
        BedAssignment x => x.EncounterId,
        DepartmentTransfer x => x.EncounterId,
        ServiceOrderItem x => x.ServiceOrder?.EncounterId
            ?? await ServiceOrders.Where(o => o.Id == x.ServiceOrderId).Select(o => (int?)o.EncounterId).FirstOrDefaultAsync(ct),
        LabResult x => x.ServiceOrderItem?.ServiceOrder?.EncounterId
            ?? await OrderItems.Where(i => i.Id == x.ServiceOrderItemId).Select(i => (int?)i.ServiceOrder!.EncounterId).FirstOrDefaultAsync(ct),
        PrescriptionItem x => x.Prescription?.EncounterId
            ?? await Prescriptions.Where(r => r.Id == x.PrescriptionId).Select(r => (int?)r.EncounterId).FirstOrDefaultAsync(ct),
        Surgery x => x.EncounterId,
        ClinicalForm x => x.EncounterId,
        MedicationAdministration x => x.EncounterId,
        SurgeryMember x => x.Surgery?.EncounterId
            ?? await Surgeries.Where(s => s.Id == x.SurgeryId).Select(s => (int?)s.EncounterId).FirstOrDefaultAsync(ct),
        _ => null
    };

    private static string Label(PropertyEntry p) => Labels.GetValueOrDefault(p.Metadata.Name, p.Metadata.Name);

    private static string Format(object? v) => v switch
    {
        null => "",
        DateTime d => d.ToDateTime(),
        Enum e => e.GetVietnameseName(),
        bool b => b ? "Có" : "Không",
        decimal m => m.ToQty(),
        _ => v.ToString() ?? ""
    };
}
