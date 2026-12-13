using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Ký xác nhận bệnh án và ghi nhận đồng ý xử lý dữ liệu cá nhân</summary>
public class RecordService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    private readonly PasswordHasher<AppUser> _hasher = new();
    public RecordService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    public static bool IsFinished(Encounter enc) => enc.Status is EncounterStatus.ExamDone or EncounterStatus.Discharged or EncounterStatus.Settled;

    public Task<List<EncounterSignature>> SignaturesAsync(int encounterId) =>
        _db.EncounterSignatures.AsNoTracking().Include(s => s.RevokedBy).Where(s => s.EncounterId == encounterId).OrderByDescending(s => s.SignedAt).ToListAsync();

    /// <summary>Nội dung hiện tại có còn khớp với nội dung đã ký</summary>
    public async Task<bool> IsIntactAsync(EncounterSignature s) =>
        Hash(s.Snapshot) == s.ContentHash && Hash(await SnapshotAsync(s.EncounterId)) == s.ContentHash;

    public async Task SignAsync(Encounter enc, string? password)
    {
        if (!IsFinished(enc)) throw new BusinessException("Chỉ ký bệnh án đã kết thúc khám hoặc đã ra viện.");
        if (enc.MainIcdId == null) throw new BusinessException("Hồ sơ chưa có chẩn đoán chính.");
        if (await _db.EncounterSignatures.AnyAsync(s => s.EncounterId == enc.Id && s.RevokedAt == null)) throw new BusinessException("Bệnh án đã được ký.");
        if (await _db.OrderItems.AnyAsync(i => i.ServiceOrder!.EncounterId == enc.Id && (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress)))
            throw new BusinessException("Còn chỉ định cận lâm sàng chưa có kết quả.");
        var user = await VerifyPasswordAsync(password);
        var snapshot = await SnapshotAsync(enc.Id);
        _db.EncounterSignatures.Add(new EncounterSignature
        {
            EncounterId = enc.Id, SignedAt = DateTime.Now, SignedById = user.Id, SignerName = user.DisplayName, Snapshot = snapshot, ContentHash = Hash(snapshot)
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ký xác nhận bệnh án", "Encounter", enc.Id, enc.PatientId, enc.Number);
    }

    public async Task RevokeAsync(Encounter enc, string? password, string? reason, bool isManager)
    {
        var s = await _db.EncounterSignatures.FirstOrDefaultAsync(x => x.EncounterId == enc.Id && x.RevokedAt == null)
            ?? throw new BusinessException("Bệnh án chưa được ký.");
        if (s.SignedById != _me.Id && !isManager) throw new BusinessException("Chỉ người đã ký hoặc ban giám đốc / quản trị được hủy chữ ký.");
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException("Nhập lý do hủy chữ ký.");
        var user = await VerifyPasswordAsync(password);
        s.RevokedAt = DateTime.Now; s.RevokedById = user.Id; s.RevokeReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy chữ ký bệnh án", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} – {s.RevokeReason}");
    }

    public async Task RecordConsentAsync(int patientId, bool granted, string? method, string? note)
    {
        if (!await _db.Patients.AnyAsync(p => p.Id == patientId)) throw new BusinessException("Không tìm thấy bệnh nhân.");
        if (string.IsNullOrWhiteSpace(method)) throw new BusinessException("Chọn hình thức xác nhận.");
        _db.PatientConsents.Add(new PatientConsent { PatientId = patientId, At = DateTime.Now, Granted = granted, Method = method.Trim(), Note = note?.Trim(), RecordedById = _me.Id });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(granted ? "Đồng ý xử lý dữ liệu" : "Rút đồng ý xử lý dữ liệu", "Patient", patientId, patientId, method);
    }

    private async Task<AppUser> VerifyPasswordAsync(string? password)
    {
        var user = await _db.Users.FindAsync(_me.Id) ?? throw new BusinessException("Phiên đăng nhập không hợp lệ.");
        if (string.IsNullOrEmpty(password) || _hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            throw new BusinessException("Mật khẩu xác nhận không đúng.");
        return user;
    }

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    /// <summary>Đọc lại từ CSDL (AsNoTracking) để giá trị lúc ký và lúc kiểm tra có cùng độ chính xác</summary>
    private async Task<string> SnapshotAsync(int id)
    {
        var rows = new List<object>();
        void Add<T>(IEnumerable<T> items, Func<T, int> key, Func<T, bool>? cancelled = null) where T : class
        {
            var names = ClinicalRecord.Fields[typeof(T)];
            foreach (var item in items.OrderBy(key))
                rows.Add(new
                {
                    Entity = typeof(T).Name, Id = key(item), Cancelled = cancelled?.Invoke(item) ?? false,
                    Values = names.Select(n => (Name: n, Value: typeof(T).GetProperty(n)!.GetValue(item)))
                        .Where(x => !(ClinicalRecord.OptionalFlags.Contains(x.Name) && x.Value is false)).ToDictionary(x => x.Name, x => x.Value)
                });
        }

        Add(await _db.Encounters.AsNoTracking().Where(x => x.Id == id).ToListAsync(), x => x.Id);
        Add(await _db.Vitals.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.ServiceOrders.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.OrderItems.AsNoTracking().Where(x => x.ServiceOrder!.EncounterId == id).ToListAsync(), x => x.Id, x => x.Status == OrderItemStatus.Cancelled);
        Add(await _db.LabResults.AsNoTracking().Where(x => x.ServiceOrderItem!.ServiceOrder!.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.Prescriptions.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id, x => x.Status == PrescriptionStatus.Cancelled);
        Add(await _db.PrescriptionItems.AsNoTracking().Where(x => x.Prescription!.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.TreatmentNotes.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.BedAssignments.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id);
        Add(await _db.DepartmentTransfers.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id);
        // Các loại thêm sau chỉ xuất hiện khi có dữ liệu nên chữ ký cũ vẫn khớp
        Add(await _db.Surgeries.AsNoTracking().Where(x => x.EncounterId == id).ToListAsync(), x => x.Id, x => x.Status == SurgeryStatus.Cancelled);
        Add(await _db.SurgeryMembers.AsNoTracking().Where(x => x.Surgery!.EncounterId == id).ToListAsync(), x => x.Id);
        return JsonSerializer.Serialize(rows);
    }
}
