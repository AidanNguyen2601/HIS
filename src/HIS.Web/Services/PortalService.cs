using static HIS.Web.Infrastructure.Lang;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Tài khoản cổng người bệnh: cấp mã kích hoạt, đặt mật khẩu, đăng nhập, khóa tạm</summary>
public class PortalService
{
    public const int MaxFailures = 5;
    public const int LockMinutes = 15;
    public const int ActivationDays = 7;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    private readonly PasswordHasher<PortalAccount> _hasher = new();
    public PortalService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant().Replace("-", ""))));

    /// <summary>Cấp (hoặc cấp lại) mã kích hoạt. Mật khẩu cũ bị hủy. Mã chỉ trả về một lần.</summary>
    public async Task<string> IssueCodeAsync(int patientId)
    {
        var patient = await _db.Patients.FindAsync(patientId) ?? throw new BusinessException(L("Không tìm thấy bệnh nhân."));
        var account = await _db.PortalAccounts.FirstOrDefaultAsync(a => a.PatientId == patientId);
        if (account == null) _db.PortalAccounts.Add(account = new PortalAccount { PatientId = patientId });
        var code = new string(Enumerable.Range(0, 10).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
        account.ActivationHash = Hash(code);
        account.ActivationExpiresAt = DateTime.Now.AddDays(ActivationDays);
        account.PasswordHash = null;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        account.IsActive = true; account.FailedCount = 0; account.LockedUntil = null;
        account.IssuedById = _me.Id; account.IssuedAt = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Cấp mã cổng người bệnh", "Patient", patientId, patientId, patient.Code);
        return code[..5] + "-" + code[5..];
    }

    public async Task SetActiveAsync(int patientId, bool active)
    {
        var account = await _db.PortalAccounts.FirstOrDefaultAsync(a => a.PatientId == patientId) ?? throw new BusinessException(L("Bệnh nhân chưa có tài khoản."));
        account.IsActive = active;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(active ? "Mở cổng người bệnh" : "Khóa cổng người bệnh", "Patient", patientId, patientId);
    }

    private Task<PortalAccount?> FindAsync(string? patientCode)
    {
        var code = (patientCode ?? "").Trim().ToUpper();
        return _db.PortalAccounts.Include(a => a.Patient).FirstOrDefaultAsync(a => a.Patient!.Code == code && a.IsActive);
    }

    private static bool IsLocked(PortalAccount a) => a.LockedUntil > DateTime.Now;

    // Không ném lỗi sau khi tăng bộ đếm: TransactionFilter sẽ hoàn tác cả lần đếm
    private async Task FailAsync(PortalAccount a)
    {
        if (++a.FailedCount >= MaxFailures) { a.FailedCount = 0; a.LockedUntil = DateTime.Now.AddMinutes(LockMinutes); }
        await _db.SaveChangesAsync();
    }

    /// <summary>Trả null nếu thông tin không đúng, mã hết hạn hoặc đang bị khóa tạm</summary>
    public async Task<PortalAccount?> ActivateAsync(string? patientCode, DateTime? dateOfBirth, string? activationCode, string password)
    {
        var a = await FindAsync(patientCode);
        if (a == null || IsLocked(a) || a.ActivationHash == null || a.ActivationExpiresAt < DateTime.Now) return null;
        if (dateOfBirth?.Date != a.Patient!.DateOfBirth.Date || Hash(activationCode ?? "") != a.ActivationHash)
        {
            await FailAsync(a);
            return null;
        }
        a.PasswordHash = _hasher.HashPassword(a, password);
        a.ActivationHash = null; a.ActivationExpiresAt = null; a.FailedCount = 0; a.LastLoginAt = DateTime.Now;
        await _db.SaveChangesAsync();
        return a;
    }

    public async Task<PortalAccount?> LoginAsync(string? patientCode, string? password)
    {
        var a = await FindAsync(patientCode);
        if (a == null || IsLocked(a) || a.PasswordHash == null) return null;
        if (string.IsNullOrEmpty(password) || _hasher.VerifyHashedPassword(a, a.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            await FailAsync(a);
            return null;
        }
        a.FailedCount = 0; a.LockedUntil = null; a.LastLoginAt = DateTime.Now;
        await _db.SaveChangesAsync();
        return a;
    }
}
