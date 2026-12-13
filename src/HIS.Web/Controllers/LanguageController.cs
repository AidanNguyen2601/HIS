using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HIS.Web.Infrastructure;

namespace HIS.Web.Controllers;

/// <summary>Đổi ngôn ngữ giao diện (nút cờ), dùng được cả khi chưa đăng nhập và trên cổng người bệnh</summary>
[AllowAnonymous]
public class LanguageController : Controller
{
    public IActionResult Set(string lang, string? returnUrl)
    {
        if (Lang.Codes.Contains(lang))
            Response.Cookies.Append(Lang.CookieName, lang, new CookieOptions { Expires = DateTimeOffset.Now.AddYears(1), HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
}
