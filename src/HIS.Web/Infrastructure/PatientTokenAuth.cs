using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Controllers;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Infrastructure;

/// <summary>
/// Token của ứng dụng di động cho người bệnh: mã hóa bằng DataProtection, hết hạn sau <see cref="Lifetime"/>.
/// Token mang theo dấu bảo mật của tài khoản nên bị vô hiệu ngay khi khóa, cấp lại mã, đổi mật khẩu hoặc đăng xuất.
/// </summary>
public class PatientTokens
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private readonly ITimeLimitedDataProtector _protector;
    public PatientTokens(IDataProtectionProvider provider) => _protector = provider.CreateProtector("HIS.PatientApp").ToTimeLimitedDataProtector();

    public (string Token, DateTime ExpiresAt) Issue(PortalAccount account) =>
        (_protector.Protect($"{account.Id}|{account.SecurityStamp}", Lifetime), DateTime.Now.Add(Lifetime));

    public (int AccountId, string Stamp)? Read(string token)
    {
        try
        {
            var parts = _protector.Unprotect(token).Split('|');
            return parts.Length == 2 && int.TryParse(parts[0], out var id) ? (id, parts[1]) : null;
        }
        catch (System.Security.Cryptography.CryptographicException) { return null; } // sai, bị sửa hoặc hết hạn
    }
}

public class PatientTokenHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Scheme_ = "PatientToken";
    public const string PatientClaim = "portal:patient";

    private readonly PatientTokens _tokens;
    private readonly HisDbContext _db;
    public PatientTokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, PatientTokens tokens, HisDbContext db)
        : base(options, logger, encoder) { _tokens = tokens; _db = db; }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return AuthenticateResult.NoResult();
        if (_tokens.Read(header["Bearer ".Length..]) is not { } token) return AuthenticateResult.Fail("Token không hợp lệ.");

        var account = await _db.PortalAccounts.AsNoTracking()
            .Where(a => a.Id == token.AccountId && a.IsActive && a.SecurityStamp == token.Stamp)
            .Select(a => new { a.Id, a.PatientId, a.Patient!.Code }).FirstOrDefaultAsync();
        if (account == null) return AuthenticateResult.Fail("Tài khoản đã khóa hoặc phiên đã bị hủy.");

        // Không dùng NameIdentifier: người bệnh không bao giờ được coi là người dùng nội bộ
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, "portal:" + account.Code),
            new Claim(PortalAuth.AccountClaim, account.Id.ToString()),
            new Claim(PatientClaim, account.PatientId.ToString()),
        }, Scheme_));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme_));
    }
}
