using static HIS.Web.Infrastructure.Lang;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using HIS.Web.ViewModels;

namespace HIS.Web.Controllers;

public class AccountController : Controller
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly StaffLoginService _login;
    private readonly SecuritySettings _cfg;
    private readonly PasswordHasher<AppUser> _hasher = new();
    public AccountController(HisDbContext db, AuditService audit, StaffLoginService login, IOptions<SecuritySettings> cfg)
    { _db = db; _audit = audit; _login = login; _cfg = cfg.Value; }

    public const string LoginRateLimit = "staff-login";

    [AllowAnonymous]
    public IActionResult Login(string? returnUrl) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost, EnableRateLimiting(LoginRateLimit)]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _login.VerifyAsync(vm.Username, vm.Password);
        if (user == null)
        {
            // Cùng một câu cho mọi trường hợp để không lộ tài khoản nào tồn tại
            ModelState.AddModelError(string.Empty, L("Tên đăng nhập hoặc mật khẩu không đúng. Sai nhiều lần thì tài khoản bị khóa tạm {0} phút.", _cfg.LockMinutes));
            return View(vm);
        }
        var mustChange = _cfg.RequirePasswordChange && (user.MustChangePassword || PasswordPolicy.Check(vm.Password, user.Username) != null);
        await StaffCookie.SignInAsync(HttpContext, user, mustChange);
        await _audit.LogAsync("Đăng nhập", "AppUser", user.Id);
        if (mustChange) return RedirectToAction(nameof(ChangePassword));
        return !string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl) ? LocalRedirect(vm.ReturnUrl) : RedirectToAction("Index", "Home");
    }
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var (result, user) = await _login.ConfirmAsync(User.GetUserId(), vm.CurrentPassword);
        if (result == PasswordConfirmation.JustLocked) return await this.SignOutLockedAsync(_audit);
        if (user == null)
        {
            ModelState.AddModelError(nameof(vm.CurrentPassword), result == PasswordConfirmation.Locked
                ? L("Tài khoản đang bị khóa tạm do nhập sai mật khẩu nhiều lần.") : L("Mật khẩu hiện tại không đúng."));
            return View(vm);
        }
        var weak = vm.NewPassword == vm.CurrentPassword ? L("Mật khẩu mới phải khác mật khẩu hiện tại.") : PasswordPolicy.Check(vm.NewPassword, user.Username);
        if (weak != null)
        {
            ModelState.AddModelError(nameof(vm.NewPassword), weak);
            return View(vm);
        }
        user.PasswordHash = _hasher.HashPassword(user, vm.NewPassword);
        user.MustChangePassword = false;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await _db.SaveChangesAsync();
        await StaffCookie.SignInAsync(HttpContext, user, false);
        await _audit.LogAsync("Đổi mật khẩu", "AppUser", user.Id);
        TempData["Success"] = L("Đã đổi mật khẩu.");
        return RedirectToAction("Index", "Home");
    }

    /// <summary>Giữ phiên khi đang nhập liệu mà chưa gửi lên máy chủ (gọi từ session.js)</summary>
    public IActionResult Ping() => NoContent();

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
