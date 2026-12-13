using static HIS.Web.Infrastructure.Lang;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Cấu hình an toàn (appsettings.json → "Security")</summary>
public class SecuritySettings
{
    /// <summary>Hiện danh sách tài khoản mẫu ở trang đăng nhập (chỉ dùng khi trình diễn)</summary>
    public bool ShowDemoAccounts { get; set; }
    /// <summary>Mật khẩu yếu / mật khẩu mẫu / mật khẩu do quản trị đặt phải đổi ngay sau khi đăng nhập</summary>
    public bool RequirePasswordChange { get; set; } = true;
    public int MaxFailedLogins { get; set; } = 5;
    public int LockMinutes { get; set; } = 15;
    /// <summary>Không thao tác quá số phút này thì phiên đăng nhập nội bộ hết hạn</summary>
    public int IdleTimeoutMinutes { get; set; } = 30;
    /// <summary>Bác sĩ, điều dưỡng chỉ mở được bệnh án liên quan đến khoa mình</summary>
    public bool DepartmentAccess { get; set; } = true;
    public int EmergencyAccessHours { get; set; } = 12;
    /// <summary>Chỉ bật khi ứng dụng CHỈ nhận kết nối qua reverse proxy</summary>
    public bool TrustForwardedHeaders { get; set; }
    /// <summary>Vai trò bắt buộc bật xác thực 2 lớp, cách nhau dấu phẩy (ví dụ "Admin,Director"); "*" = mọi vai trò</summary>
    public string TwoFactorRoles { get; set; } = "";

    public bool RequiresTwoFactor(string role) =>
        TwoFactorRoles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(r => r == "*" || r.Equals(role, StringComparison.OrdinalIgnoreCase));
}

public static class SecurityClaims
{
    public const string Stamp = "stamp";
    public const string MustChangePassword = "pwd:change";
    public const string MustSetUpTwoFactor = "2fa:setup";
}

public static class PasswordPolicy
{
    public const int MinLength = 8;

    /// <summary>Trả null nếu đạt, ngược lại là lý do</summary>
    public static string? Check(string? password, string? username)
    {
        if (password == null || password.Length < MinLength) return L("Mật khẩu tối thiểu {0} ký tự.", MinLength);
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit)) return L("Mật khẩu phải có cả chữ và số.");
        if (string.Equals(password, DbSeeder.DemoPassword, StringComparison.OrdinalIgnoreCase)) return L("Không dùng mật khẩu mẫu.");
        if (!string.IsNullOrEmpty(username) && password.Contains(username, StringComparison.OrdinalIgnoreCase)) return L("Mật khẩu không được chứa tên đăng nhập.");
        return null;
    }
}

/// <summary>Kết quả xác nhận lại mật khẩu của người đang đăng nhập. JustLocked: lần sai này làm tài khoản bị khóa.</summary>
public enum PasswordConfirmation { Ok, Wrong, Locked, JustLocked }

/// <summary>Đăng nhập nội bộ: khóa tạm sau nhiều lần sai</summary>
public class StaffLoginService
{
    private readonly HisDbContext _db;
    private readonly SecuritySettings _cfg;
    private readonly PasswordHasher<AppUser> _hasher = new();
    private readonly SecretProtector? _secrets;
    public StaffLoginService(HisDbContext db, IOptions<SecuritySettings> cfg, SecretProtector? secrets = null) { _db = db; _cfg = cfg.Value; _secrets = secrets; }

    /// <summary>Trả null nếu sai hoặc đang bị khóa. Không ném lỗi: bộ đếm phải được lưu lại.</summary>
    public async Task<AppUser?> VerifyAsync(string? username, string? password, string? code = null)
    {
        var name = (username ?? "").Trim().ToLower();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == name && u.IsActive);
        if (user == null || user.LockedUntil > DateTime.Now) return null;
        if (!Matches(user, password))
        {
            await RecordFailureAsync(user);
            return null;
        }
        if (user.TotpSecret != null)
        {
            // Thiếu mã thì chỉ từ chối; mã sai mới tính vào bộ đếm khóa tài khoản
            if (string.IsNullOrWhiteSpace(code)) return null;
            // Không giải mã được (mất khóa) thì từ chối, không bao giờ bỏ qua lớp thứ hai
            var secret = _secrets == null ? user.TotpSecret : _secrets.Unprotect(user.TotpSecret);
            if (secret == null) return null;
            var step = Totp.Verify(secret, code, user.TotpLastStep, DateTime.UtcNow);
            if (step == null) { await RecordFailureAsync(user); return null; }
            user.TotpLastStep = step.Value;
        }
        user.FailedCount = 0; user.LockedUntil = null; user.LastLoginAt = DateTime.Now;
        await _db.SaveChangesAsync();
        return user;
    }

    /// <summary>
    /// Xác nhận lại mật khẩu trước thao tác nhạy cảm (ký, hủy ký, đổi mật khẩu), dùng chung bộ đếm với đăng nhập.
    /// Không ném lỗi: ném lỗi sẽ hủy giao dịch và mất bộ đếm. Phải gọi trong giao dịch của request (POST).
    /// </summary>
    public async Task<(PasswordConfirmation Result, AppUser? User)> ConfirmAsync(int userId, string? password)
    {
        // Xếp hàng các lần thử song song để không thử được quá giới hạn
        await _db.LockAsync($"pwd:{userId}");
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
        if (user == null || user.LockedUntil > DateTime.Now) return (PasswordConfirmation.Locked, null);
        if (string.IsNullOrEmpty(password)) return (PasswordConfirmation.Wrong, null);
        if (!Matches(user, password))
        {
            if (!await RecordFailureAsync(user)) return (PasswordConfirmation.Wrong, null);
            // Bị khóa do dò mật khẩu trên máy đang đăng nhập: kết thúc mọi phiên của tài khoản
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync();
            return (PasswordConfirmation.JustLocked, null);
        }
        if (user.FailedCount != 0) { user.FailedCount = 0; await _db.SaveChangesAsync(); }
        return (PasswordConfirmation.Ok, user);
    }

    private bool Matches(AppUser user, string? password) =>
        !string.IsNullOrEmpty(password) && _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

    /// <summary>Trả true nếu lần sai này làm tài khoản bị khóa</summary>
    private async Task<bool> RecordFailureAsync(AppUser user)
    {
        // Tăng ngay trong CSDL để các lần thử song song không ghi đè bộ đếm của nhau
        await _db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedCount, u => u.FailedCount + 1));
        var until = DateTime.Now.AddMinutes(_cfg.LockMinutes);
        var locked = await _db.Users.Where(u => u.Id == user.Id && u.FailedCount >= _cfg.MaxFailedLogins)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockedUntil, until).SetProperty(u => u.FailedCount, 0));
        await _db.Entry(user).ReloadAsync();
        if (locked > 0)
        {
            await AlertService.RaiseAsync(_db, "account-locked", user.Username, $"Tài khoản {user.Username} bị khóa tạm do nhập sai nhiều lần.");
            await _db.SaveChangesAsync();
        }
        return locked > 0;
    }
}

/// <summary>Phân quyền theo khoa cho bác sĩ, điều dưỡng, kèm truy cập khẩn cấp có ghi nhật ký</summary>
public class EncounterAccessService
{
    private readonly HisDbContext _db;
    private readonly SecuritySettings _cfg;
    public EncounterAccessService(HisDbContext db, IOptions<SecuritySettings> cfg) { _db = db; _cfg = cfg.Value; }

    public bool Restricts(ClaimsPrincipal user) => _cfg.DepartmentAccess && (user.IsInRole(AppRoles.Doctor) || user.IsInRole(AppRoles.Nurse));

    public async Task<bool> CanAccessAsync(ClaimsPrincipal user, int encounterId)
    {
        if (!Restricts(user)) return true;
        var uid = user.GetUserId();
        var dept = user.GetDepartmentId();
        // Hồ sơ không tồn tại: để action tự trả lỗi
        if (!await _db.Encounters.AnyAsync(e => e.Id == encounterId)) return true;
        // Bác sĩ điều trị; khoa đang quản lý; khoa của phòng khám
        if (await _db.Encounters.AnyAsync(e => e.Id == encounterId
                && (e.DoctorId == uid || (dept != null && (e.DepartmentId == dept || e.ExamRoom!.DepartmentId == dept))))) return true;
        // Khoa thực hiện dịch vụ được chỉ định (hội chẩn, thủ thuật)
        if (dept != null && await _db.OrderItems.AnyAsync(i => i.ServiceOrder!.EncounterId == encounterId
                && i.ServiceItem!.DepartmentId == dept && i.Status != OrderItemStatus.Cancelled)) return true;
        // Thành viên ekip phẫu thuật
        if (await _db.SurgeryMembers.AnyAsync(m => m.UserId == uid
                && _db.Surgeries.Any(s => s.Id == m.SurgeryId && s.EncounterId == encounterId))) return true;
        var now = DateTime.Now;
        return await _db.EmergencyAccesses.AnyAsync(a => a.UserId == uid && a.EncounterId == encounterId && a.ExpiresAt > now);
    }

    /// <summary>Các hồ sơ trong danh sách mà người này không mở được: ẩn chẩn đoán ở màn hình danh sách</summary>
    public async Task<HashSet<int>> HiddenAsync(ClaimsPrincipal user, IEnumerable<int> encounterIds)
    {
        var hidden = new HashSet<int>();
        if (!Restricts(user)) return hidden;
        foreach (var id in encounterIds)
            if (!await CanAccessAsync(user, id)) hidden.Add(id);
        return hidden;
    }

    public async Task GrantEmergencyAsync(int userId, int encounterId, string? reason)
    {
        if (reason == null || reason.Trim().Length < 10) throw new BusinessException(L("Ghi rõ lý do truy cập khẩn cấp (ít nhất 10 ký tự)."));
        var now = DateTime.Now;
        _db.EmergencyAccesses.Add(new EmergencyAccess
        {
            UserId = userId, EncounterId = encounterId, Reason = reason.Trim(), At = now, ExpiresAt = now.AddHours(_cfg.EmergencyAccessHours)
        });
        var username = await _db.Users.Where(u => u.Id == userId).Select(u => u.Username).FirstOrDefaultAsync();
        await AlertService.RaiseAsync(_db, "emergency-access", $"{userId}:{encounterId}", $"Tài khoản {username} dùng quyền truy cập khẩn cấp bệnh án. Xem nhật ký truy cập.");
        await _db.SaveChangesAsync();
    }
}
