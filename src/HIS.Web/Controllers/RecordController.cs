using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Ký xác nhận bệnh án, lịch sử sửa đổi, đồng ý xử lý dữ liệu cá nhân</summary>
public class RecordController : Controller
{
    private const string Signers = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Doctor;
    private readonly HisDbContext _db;
    private readonly RecordService _records;
    private readonly AuditService _audit;
    private readonly StaffLoginService _login;
    public RecordController(HisDbContext db, RecordService records, AuditService audit, StaffLoginService login)
    { _db = db; _records = records; _audit = audit; _login = login; }

    private async Task<Encounter> GetAsync(int id) =>
        await _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));

    private IActionResult BackToRecord(int id) => RedirectToAction("Details", "Encounter", new { id });

    [HttpPost, Authorize(Roles = Signers)]
    public async Task<IActionResult> Sign(int id, string? password)
    {
        var (user, failed) = await ConfirmPasswordAsync(id, password);
        if (user == null) return failed!;
        await _records.SignAsync(await GetAsync(id), user);
        TempData["Success"] = L("Đã ký xác nhận. Nội dung chuyên môn của bệnh án đã được khóa.");
        return BackToRecord(id);
    }

    [HttpPost, Authorize(Roles = Signers)]
    public async Task<IActionResult> Revoke(int id, string? password, string? reason)
    {
        var (user, failed) = await ConfirmPasswordAsync(id, password);
        if (user == null) return failed!;
        await _records.RevokeAsync(await GetAsync(id), user, reason, User.InAny(AppRoles.Managers));
        TempData["Success"] = L("Đã hủy chữ ký. Bệnh án được mở lại để sửa.");
        return BackToRecord(id);
    }

    /// <summary>Sai mật khẩu thì trả về trang kết quả (không ném lỗi, để số lần sai được lưu)</summary>
    private async Task<(AppUser? User, IActionResult? Failed)> ConfirmPasswordAsync(int encounterId, string? password)
    {
        var (result, user) = await _login.ConfirmAsync(User.GetUserId(), password);
        if (result == PasswordConfirmation.Ok) return (user, null);
        if (result == PasswordConfirmation.JustLocked) return (null, await this.SignOutLockedAsync(_audit));
        TempData["Error"] = result == PasswordConfirmation.Locked
            ? L("Tài khoản đang bị khóa tạm do nhập sai mật khẩu nhiều lần.") : L("Mật khẩu xác nhận không đúng.");
        return (null, BackToRecord(encounterId));
    }

    [Authorize(Roles = AppRoles.MedicalRecord)]
    public async Task<IActionResult> Changes(int id)
    {
        var enc = await GetAsync(id);
        ViewBag.Changes = await _db.RecordChanges.Where(c => c.EncounterId == id).OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync();
        await _audit.LogAsync("Xem lịch sử sửa đổi", "Encounter", id, enc.PatientId, enc.Number);
        return View(enc);
    }

    [HttpPost, Authorize(Roles = AppRoles.Reception)]
    public async Task<IActionResult> Consent(int id, bool granted, string? method, string? note)
    {
        await _records.RecordConsentAsync(id, granted, method, note);
        TempData["Success"] = granted ? L("Đã ghi nhận đồng ý xử lý dữ liệu cá nhân.") : L("Đã ghi nhận việc rút đồng ý.");
        return RedirectToAction("Details", "Patients", new { id });
    }
}
