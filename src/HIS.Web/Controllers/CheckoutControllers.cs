using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Controllers;

/// <summary>Bước chọn bảo hiểm và thanh toán sau khi đặt lịch trên web; cũng là nơi cổng thanh toán quay về</summary>
[AllowAnonymous]
public class CheckoutController : Controller
{
    private readonly CheckoutService _checkout;
    private readonly HisDbContext _db;
    private readonly HisSettings _cfg;
    public CheckoutController(CheckoutService checkout, HisDbContext db, IOptions<HisSettings> cfg) { _checkout = checkout; _db = db; _cfg = cfg.Value; }

    private async Task<IActionResult> FormAsync(string? token)
    {
        var info = await _checkout.GetAsync(token);
        if (info == null) return NotFound();
        ViewBag.Token = token;
        return View(nameof(Index), info);
    }

    public Task<IActionResult> Index(string? token) => FormAsync(token);

    [HttpPost, EnableRateLimiting(PublicPages.RateLimit)]
    public async Task<IActionResult> Index(string? token, string? coverage, string? cardNo, string? insurer, string? policyNo)
    {
        try
        {
            var (_, url) = await _checkout.ChooseAsync(token, coverage, cardNo, insurer, policyNo,
                $"{Request.Scheme}://{Request.Host}{Request.PathBase}", HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1");
            return url != null ? Redirect(url) : RedirectToAction(nameof(Index), new { token });
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            ViewBag.Error = ex.Message;
            return await FormAsync(token);
        }
    }

    /// <summary>Cổng giả lập để chạy thử khi chưa có mã merchant; chỉ mở khi cấu hình His:PaymentSimulator</summary>
    public async Task<IActionResult> Simulator(string? txn)
    {
        if (_checkout.Gateway != "Simulator") return NotFound();
        var order = await _db.PaymentOrders.FirstOrDefaultAsync(o => o.TxnRef == txn);
        return order == null ? NotFound() : View(order);
    }

    [HttpPost]
    public async Task<IActionResult> Simulator(string? txn, bool success)
    {
        if (_checkout.Gateway != "Simulator") return NotFound();
        var result = await _checkout.CompleteAsync(txn, success, null, "SIM" + DateTime.Now.ToString("HHmmss"), success ? "00" : "24");
        return result.Order == null ? NotFound() : await ResultAsync(result.Order);
    }

    private Dictionary<string, string> Values => Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString());

    private Task<PaymentResult> FromVnPayAsync(Dictionary<string, string> v) => _checkout.CompleteAsync(
        v.GetValueOrDefault("vnp_TxnRef"),
        v.GetValueOrDefault("vnp_ResponseCode") == "00" && v.GetValueOrDefault("vnp_TransactionStatus", "00") == "00",
        decimal.TryParse(v.GetValueOrDefault("vnp_Amount"), out var amount) ? amount / 100 : -1,
        v.GetValueOrDefault("vnp_TransactionNo"), v.GetValueOrDefault("vnp_ResponseCode"));

    /// <summary>Người bệnh quay về từ VNPay. Chữ ký đúng mới ghi nhận.</summary>
    public async Task<IActionResult> VnPayReturn()
    {
        var values = Values;
        if (!VnPay.Verify(_cfg.VnPayHashSecret.Trim(), values)) return BadRequest(L("Chữ ký thanh toán không hợp lệ."));
        var result = await FromVnPayAsync(values);
        return result.Order == null ? NotFound() : await ResultAsync(result.Order);
    }

    /// <summary>VNPay gọi máy chủ để báo kết quả (cần địa chỉ công khai)</summary>
    public async Task<IActionResult> VnPayIpn()
    {
        var values = Values;
        var code = VnPay.Verify(_cfg.VnPayHashSecret.Trim(), values) ? (await FromVnPayAsync(values)).Code : "97";
        return Content($$"""{"RspCode":"{{code}}","Message":"{{(code == "00" ? "Confirm Success" : "Not updated")}}"}""", "application/json");
    }

    private async Task<IActionResult> ResultAsync(PaymentOrder order)
    {
        ViewBag.Token = await _db.Appointments.Where(a => a.Id == order.AppointmentId).Select(a => a.PayToken).FirstOrDefaultAsync();
        return View("Result", order);
    }
}

/// <summary>Đối soát tiền thu trực tuyến và đánh dấu khoản đã hoàn</summary>
[Authorize(Roles = AppRoles.Finance)]
public class OnlinePaymentController : Controller
{
    private readonly HisDbContext _db;
    public OnlinePaymentController(HisDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var orders = await _db.PaymentOrders.AsNoTracking().Include(o => o.Appointment).Include(o => o.Payment)
            .Where(o => o.Status == PaymentOrderStatus.Paid || o.Status == PaymentOrderStatus.Refunded)
            .OrderByDescending(o => o.PaidAt).Take(200).ToListAsync();
        // Cần hoàn: đã trả nhưng lịch bị hủy, phiếu thu bị hủy, hoặc trả trùng cho một lịch đã có phiếu thu
        var applied = orders.Where(o => o.PaymentId != null).Select(o => o.AppointmentId).ToHashSet();
        ViewBag.Refundable = orders.Where(o => o.Status == PaymentOrderStatus.Paid
            && (o.Appointment!.Status == AppointmentStatus.Cancelled || o.Payment?.IsCancelled == true || (o.PaymentId == null && applied.Contains(o.AppointmentId))))
            .Select(o => o.Id).ToHashSet();
        return View(orders);
    }

    [HttpPost]
    public async Task<IActionResult> Refunded(int id, [FromServices] AuditService audit)
    {
        var order = await _db.PaymentOrders.Include(o => o.Appointment).FirstOrDefaultAsync(o => o.Id == id && o.Status == PaymentOrderStatus.Paid)
            ?? throw new BusinessException(L("Không tìm thấy giao dịch."));
        if (order.PaymentId != null && !await _db.Payments.AnyAsync(p => p.Id == order.PaymentId && p.IsCancelled))
            throw new BusinessException(L("Khoản này đang nằm trên phiếu thu của hồ sơ; hủy phiếu thu trước."));
        order.Status = PaymentOrderStatus.Refunded;
        await _db.SaveChangesAsync();
        await audit.LogAsync("Hoàn tiền trực tuyến", "Appointment", order.AppointmentId, order.Appointment!.PatientId, $"{order.TxnRef} – {order.Amount.ToMoney()} đ");
        TempData["Success"] = L("Đã đánh dấu hoàn tiền.");
        return RedirectToAction(nameof(Index));
    }
}
