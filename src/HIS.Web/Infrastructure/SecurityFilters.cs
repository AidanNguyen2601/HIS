using static HIS.Web.Infrastructure.Lang;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Infrastructure;

/// <summary>
/// Chặn bác sĩ / điều dưỡng mở bệnh án ngoài phạm vi khoa. Khai báo tập trung tại đây:
/// thêm action mới làm việc với bệnh án thì bổ sung vào <see cref="EncounterIdAsync"/>.
/// </summary>
public class EncounterAccessFilter : IAsyncActionFilter
{
    private readonly HisDbContext _db;
    private readonly EncounterAccessService _access;
    public EncounterAccessFilter(HisDbContext db, EncounterAccessService access) { _db = db; _access = access; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (_access.Restricts(user) && context.ActionDescriptor is ControllerActionDescriptor action
            && await EncounterIdAsync(action.ControllerName, action.ActionName, context.ActionArguments) is int encounterId
            && !await _access.CanAccessAsync(user, encounterId))
        {
            var request = context.HttpContext.Request;
            // Sau khi được cấp quyền thì quay lại trang đang xem (POST: quay về bệnh án)
            var back = HttpMethods.IsGet(request.Method) ? request.Path + request.QueryString : $"/Encounter/Details/{encounterId}";
            context.Result = new RedirectToActionResult("Emergency", "Access", new { id = encounterId, returnUrl = back });
            return;
        }
        await next();
    }

    private async Task<int?> EncounterIdAsync(string controller, string action, IDictionary<string, object?> args)
    {
        int? Arg(string name) => args.TryGetValue(name, out var v) && v is int i ? i : null;
        var id = Arg("id");
        switch (controller)
        {
            case "Encounter" when action == "PrintOrder":
                return await _db.ServiceOrders.Where(o => o.Id == id).Select(o => (int?)o.EncounterId).FirstOrDefaultAsync();
            case "Encounter" when action == "PrintRx":
                return await _db.Prescriptions.Where(p => p.Id == id).Select(p => (int?)p.EncounterId).FirstOrDefaultAsync();
            case "Encounter" when action != "Icd":
            case "Supply":
            case "Ai":
            case "ClinicalForm":
            case "Nursing":
            case "Transfusion":
                return id;
            case "Record" when action != "Consent":
                return id;
            case "Surgery" when action is "Details" or "Start" or "Complete" or "Cancel":
                return await _db.Surgeries.Where(s => s.Id == id).Select(s => (int?)s.EncounterId).FirstOrDefaultAsync();
            case "Surgery" when action == "Schedule":
            case "Paraclinical" when id != null:
                return await _db.OrderItems.Where(i => i.Id == id).Select(i => (int?)i.ServiceOrder!.EncounterId).FirstOrDefaultAsync();
            case "Queue" when action == "Call":
                return Arg("encounterId");
            default:
                return null;
        }
    }
}

public static class StaffCookie
{
    /// <summary>Tài khoản vừa bị khóa vì nhập sai mật khẩu xác nhận: ghi nhật ký, đăng xuất, về trang đăng nhập</summary>
    public static async Task<IActionResult> SignOutLockedAsync(this Controller c, AuditService audit)
    {
        await audit.LogAsync("Khóa tạm do sai mật khẩu xác nhận", "AppUser", c.User.GetUserId());
        await c.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        c.TempData["Error"] = Lang.L("Nhập sai mật khẩu quá nhiều lần: tài khoản bị khóa tạm và đã đăng xuất.");
        return c.RedirectToAction("Login", "Account");
    }

    public static async Task SignInAsync(HttpContext http, AppUser user, bool mustChangePassword)
    {
        var cfg = http.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<SecuritySettings>>().Value;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role),
            new(ClaimsExtensions.FullNameClaim, user.DisplayName),
            new(SecurityClaims.Stamp, user.SecurityStamp),
        };
        if (user.DepartmentId.HasValue) claims.Add(new Claim(ClaimsExtensions.DepartmentClaim, user.DepartmentId.Value.ToString()));
        if (mustChangePassword) claims.Add(new Claim(SecurityClaims.MustChangePassword, "1"));
        if (user.TotpSecret == null && cfg.RequiresTwoFactor(user.Role)) claims.Add(new Claim(SecurityClaims.MustSetUpTwoFactor, "1"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        http.User = principal;
    }

    /// <summary>Tài khoản bị khóa, đổi vai trò / khoa / mật khẩu thì phiên cũ hết hiệu lực ngay</summary>
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<HisDbContext>();
        var id = context.Principal!.GetUserId();
        var stamp = context.Principal!.FindFirst(SecurityClaims.Stamp)?.Value ?? "";
        if (await db.Users.AnyAsync(u => u.Id == id && u.IsActive && u.SecurityStamp == stamp)) return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
