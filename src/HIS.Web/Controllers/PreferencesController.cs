using Microsoft.AspNetCore.Mvc;
using HIS.Web.Infrastructure;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Lưu cài đặt giao diện của chính người đang đăng nhập (gọi từ js/prefs.js)</summary>
public class PreferencesController : Controller
{
    private readonly PreferenceService _prefs;
    public PreferencesController(PreferenceService prefs) => _prefs = prefs;

    [HttpPost]
    public async Task<IActionResult> Save(string? key, string? value)
    {
        await _prefs.SaveAsync(User.GetUserId(), key, value);
        return NoContent();
    }
}
