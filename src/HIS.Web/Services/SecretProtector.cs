using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace HIS.Web.Services;

/// <summary>Khóa bí mật lưu dạng rõ từ bản cũ được mã hóa lại khi khởi động</summary>
public static class SecretMigration
{
    public static async Task ProtectPlainSecretsAsync(IServiceProvider root)
    {
        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HIS.Web.Data.HisDbContext>();
        var secrets = scope.ServiceProvider.GetRequiredService<SecretProtector>();
        var plain = await db.Users.Where(u => u.TotpSecret != null && !u.TotpSecret.StartsWith("enc:")).ToListAsync();
        foreach (var user in plain) user.TotpSecret = secrets.Protect(user.TotpSecret!);
        if (plain.Count > 0) await db.SaveChangesAsync();
    }
}

/// <summary>
/// Mã hóa bí mật lưu trong CSDL (khóa xác thực 2 lớp) bằng Data Protection. Khóa giải mã nằm ở volume khóa của ứng dụng,
/// không nằm trong CSDL: lộ CSDL hay bản sao lưu chưa đủ để tạo mã. Mất volume khóa thì phải gỡ xác thực 2 lớp và bật lại.
/// </summary>
public class SecretProtector
{
    private const string Prefix = "enc:";
    private readonly IDataProtector _protector;
    public SecretProtector(IDataProtectionProvider provider) => _protector = provider.CreateProtector("HIS.TotpSecret");

    public static bool IsProtected(string stored) => stored.StartsWith(Prefix, StringComparison.Ordinal);

    public string Protect(string plain) => Prefix + _protector.Protect(plain);

    /// <summary>Giá trị cũ chưa mã hóa được trả nguyên; không giải mã được thì trả null</summary>
    public string? Unprotect(string stored)
    {
        if (!IsProtected(stored)) return stored;
        try { return _protector.Unprotect(stored[Prefix.Length..]); }
        catch (CryptographicException) { return null; }
    }
}
