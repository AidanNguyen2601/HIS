using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

/// <summary>Những gì người đặt lịch thấy ở bước chọn bảo hiểm và thanh toán</summary>
public record CheckoutInfo(
    string Number, DateTime ScheduledAt, string Doctor, string Room, string Specialty,
    decimal FeeAmount, decimal? BhytAmount, string? Coverage, string? CardNo, string? Insurer, string? PolicyNo,
    decimal Amount, decimal Paid, bool Online, bool Open);

/// <summary>Kết quả cổng thanh toán báo về; Code theo quy ước trả lời IPN của VNPay</summary>
public record PaymentResult(string Code, PaymentOrder? Order);

/// <summary>
/// Bước sau khi đặt lịch theo chuyên khoa: chọn BHYT hoặc bảo hiểm tư nhân, rồi trả phí khám qua cổng.
/// Người đặt nhận một mã bí mật (Appointment.PayToken); ai giữ mã thì thao tác được trên đúng lịch đó.
/// </summary>
public class CheckoutService
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    public CheckoutService(HisDbContext db, AuditService audit, IOptions<HisSettings> cfg) { _db = db; _audit = audit; _cfg = cfg.Value; }

    /// <summary>Tên cổng đang dùng; null khi chưa cấu hình (chỉ trả tại quầy)</summary>
    public string? Gateway => _cfg.VnPayTmnCode.Trim() != "" && _cfg.VnPayHashSecret.Trim() != "" ? "VNPay" : _cfg.PaymentSimulator ? "Simulator" : null;

    private Task<Appointment?> FindAsync(string? token) => token is { Length: 32 }
        ? _db.Appointments.Include(a => a.Room).Include(a => a.Doctor).Include(a => a.Patient).Include(a => a.ServiceItem).FirstOrDefaultAsync(a => a.PayToken == token)
        : Task.FromResult<Appointment?>(null);

    /// <summary>
    /// Số tiền trả trước. Bảo hiểm tư nhân và dịch vụ ngoài danh mục BHYT: đủ giá thu phí (người bệnh tự đòi bảo hiểm).
    /// BHYT: phần cùng chi trả tạm tính như đúng tuyến; số chính xác chốt khi quyết toán lượt khám.
    /// </summary>
    public decimal Amount(ServiceItem service, Coverage coverage, string? cardNo)
    {
        if (coverage != Coverage.Bhyt || !service.IsBhyt || !BhytCard.IsValidFormat(cardNo)) return service.FeePrice;
        var encounter = new Encounter { Category = PatientCategory.Bhyt, CardNo = cardNo, BenefitPct = BhytCard.BenefitPct(cardNo!), IsRightRoute = true };
        var charge = new Charge { Quantity = 1, UnitPrice = service.BhytPrice, BhytUnitPrice = service.BhytPrice, IsBhytCovered = true, BhytRatePct = 100, OrderedAt = DateTime.Now };
        return BillingCalculator.Compute(encounter, new[] { charge }, Array.Empty<Payment>(), _cfg).PatientPays;
    }

    public async Task<CheckoutInfo?> GetAsync(string? token)
    {
        var a = await FindAsync(token);
        if (a?.ServiceItem == null) return null;
        var specialty = await _db.DoctorProfiles.Where(p => p.Id == a.DoctorId).Select(p => p.Specialty!.Name).FirstOrDefaultAsync();
        var paid = await _db.PaymentOrders.Where(o => o.AppointmentId == a.Id && o.Status == PaymentOrderStatus.Paid).SumAsync(o => o.Amount);
        var cardNo = a.InsuranceCardNo ?? a.Patient?.InsuranceCardNo;
        return new CheckoutInfo(a.Number, a.ScheduledAt, $"{a.Doctor?.Title} {a.Doctor?.FullName}".Trim(), a.Room!.Name, specialty ?? "",
            a.ServiceItem.FeePrice, BhytCard.IsValidFormat(cardNo) ? Amount(a.ServiceItem, Coverage.Bhyt, cardNo) : null,
            a.Coverage == Coverage.None ? null : a.Coverage.ToString().ToLowerInvariant(), cardNo, a.InsurerName, a.PolicyNo,
            a.Coverage == Coverage.None ? 0 : Amount(a.ServiceItem, a.Coverage, a.InsuranceCardNo), paid,
            Gateway != null, a.Status == AppointmentStatus.Booked);
    }

    /// <summary>Ghi hình thức bảo hiểm; còn tiền phải trả và có cổng thì trả về địa chỉ thanh toán</summary>
    public async Task<(decimal Amount, string? PayUrl)> ChooseAsync(string? token, string? coverage, string? cardNo, string? insurer, string? policyNo, string baseUrl, string ip)
    {
        var a = await FindAsync(token);
        if (a?.ServiceItem == null) throw new BusinessException(L("Không tìm thấy lịch hẹn."));
        if (a.Status != AppointmentStatus.Booked) throw new BusinessException(L("Lịch hẹn này không còn chờ khám."));
        await _db.LockAsync($"checkout:{a.Id}");
        if (await _db.PaymentOrders.AnyAsync(o => o.AppointmentId == a.Id && o.Status == PaymentOrderStatus.Paid))
            throw new BusinessException(L("Lịch hẹn này đã thanh toán."));
        switch (coverage)
        {
            case "bhyt":
                var card = (cardNo ?? "").Replace(" ", "").ToUpperInvariant();
                if (!BhytCard.IsValidFormat(card)) throw new BusinessException(L("Số thẻ BHYT không đúng định dạng (15 ký tự: 2 chữ + 13 số, ký tự thứ 3 là mức hưởng 1–5)."));
                if (a.Patient?.InsuranceCardNo == card && a.Patient.InsuranceTo < a.ScheduledAt.Date)
                    throw new BusinessException(L("Thẻ BHYT đã hết hạn vào ngày khám."));
                a.Coverage = Coverage.Bhyt; a.InsuranceCardNo = card; a.InsurerName = null; a.PolicyNo = null;
                break;
            case "private":
                insurer = insurer?.Trim() ?? ""; policyNo = policyNo?.Trim() ?? "";
                if (insurer.Length is < 2 or > 100) throw new BusinessException(L("Nhập tên công ty bảo hiểm."));
                if (policyNo.Length is < 3 or > 50) throw new BusinessException(L("Nhập số hợp đồng / thẻ bảo hiểm."));
                a.Coverage = Coverage.Private; a.InsurerName = insurer; a.PolicyNo = policyNo; a.InsuranceCardNo = null;
                break;
            default:
                throw new BusinessException(L("Chọn BHYT hoặc bảo hiểm tư nhân."));
        }
        var amount = Amount(a.ServiceItem, a.Coverage, a.InsuranceCardNo);
        var gateway = Gateway;
        if (amount <= 0 || gateway == null) { await _db.SaveChangesAsync(); return (amount, null); }

        var now = DateTime.Now;
        var order = new PaymentOrder
        {
            TxnRef = $"{a.Id}-{now:yyMMddHHmmss}{RandomNumberGenerator.GetInt32(1000):000}", AppointmentId = a.Id,
            Amount = amount, Gateway = gateway, CreatedAt = now
        };
        _db.PaymentOrders.Add(order);
        await _db.SaveChangesAsync();
        var url = gateway == "VNPay"
            ? VnPay.PaymentUrl(_cfg.VnPayUrl, _cfg.VnPayTmnCode.Trim(), _cfg.VnPayHashSecret.Trim(), order, "Phi kham " + a.Number, $"{baseUrl}/Checkout/VnPayReturn", ip)
            : $"{baseUrl}/Checkout/Simulator?txn={order.TxnRef}";
        return (amount, url);
    }

    /// <summary>Ghi kết quả từ cổng. Gọi lại nhiều lần cho cùng giao dịch chỉ có tác dụng lần đầu.</summary>
    public async Task<PaymentResult> CompleteAsync(string? txnRef, bool success, decimal? amount, string? gatewayNo, string? responseCode)
    {
        // Trang quay về và IPN là yêu cầu GET, bộ lọc giao dịch chung không mở giao dịch cho chúng
        await using var tx = _db.Database.CurrentTransaction == null ? await _db.Database.BeginTransactionAsync() : null;
        await _db.LockAsync("payment:" + txnRef);
        var order = await _db.PaymentOrders.Include(o => o.Appointment).FirstOrDefaultAsync(o => o.TxnRef == txnRef);
        if (order == null) return new PaymentResult("01", null);
        if (amount.HasValue && amount != order.Amount) return new PaymentResult("04", order);
        if (order.Status != PaymentOrderStatus.Pending) return new PaymentResult("02", order);
        order.Status = success ? PaymentOrderStatus.Paid : PaymentOrderStatus.Failed;
        order.GatewayNo = gatewayNo is { Length: > 50 } ? gatewayNo[..50] : gatewayNo;
        order.ResponseCode = responseCode is { Length: > 10 } ? responseCode[..10] : responseCode;
        if (success) order.PaidAt = DateTime.Now;
        await _db.SaveChangesAsync();
        if (success)
        {
            var a = order.Appointment!;
            // Trả tiền sau khi đã tiếp đón: ghi ngay vào hồ sơ
            if (a.Status == AppointmentStatus.Arrived && a.EncounterId.HasValue) await OnlinePayments.ApplyAsync(_db, a.Id, a.EncounterId.Value);
            await _audit.LogAsync("Thanh toán trực tuyến", "Appointment", a.Id, a.PatientId, $"{a.Number} – {order.Amount.ToMoney()} đ – {order.Gateway} {order.GatewayNo}");
        }
        if (tx != null) await tx.CommitAsync();
        return new PaymentResult("00", order);
    }
}

/// <summary>Đưa tiền đã trả trực tuyến vào hồ sơ khám, để thu ngân không thu lại</summary>
public static class OnlinePayments
{
    public static async Task ApplyAsync(HisDbContext db, int appointmentId, int encounterId)
    {
        // Chỉ một lần thanh toán vào hồ sơ; lần trả trùng (nếu có) nằm ở danh sách cần hoàn
        if (await db.PaymentOrders.AnyAsync(o => o.AppointmentId == appointmentId && o.PaymentId != null)) return;
        var order = await db.PaymentOrders.Where(o => o.AppointmentId == appointmentId && o.Status == PaymentOrderStatus.Paid).OrderBy(o => o.PaidAt).FirstOrDefaultAsync();
        if (order == null) return;
        var now = DateTime.Now;
        var payment = new Payment
        {
            Number = await DocNumbers.NextAsync(db, db.Payments.Select(x => x.Number), "TT", now), EncounterId = encounterId, Kind = PaymentKind.Prepayment,
            Method = PaymentMethod.Transfer, Amount = order.Amount, PaidAt = now, ConfirmedAt = order.PaidAt,
            Note = $"Thanh toán trực tuyến {order.Gateway} {order.TxnRef} ngày {order.PaidAt:dd/MM/yyyy}"
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        order.PaymentId = payment.Id;
        foreach (var c in await db.Charges.Where(c => c.EncounterId == encounterId && !c.IsCancelled && c.PrepaymentId == null).ToListAsync())
            c.PrepaymentId = payment.Id;
        await db.SaveChangesAsync();
    }
}

/// <summary>Chữ ký và địa chỉ thanh toán VNPay (phiên bản 2.1.0): tham số xếp theo tên, ký HMAC-SHA512</summary>
public static class VnPay
{
    public static string Query(IEnumerable<KeyValuePair<string, string>> values) => string.Join("&", values
        .Where(v => v.Value != "").OrderBy(v => v.Key, StringComparer.Ordinal)
        .Select(v => WebUtility.UrlEncode(v.Key) + "=" + WebUtility.UrlEncode(v.Value)));

    public static string Sign(string secret, string data) =>
        Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();

    public static string PaymentUrl(string endpoint, string tmnCode, string secret, PaymentOrder order, string info, string returnUrl, string ip)
    {
        var query = Query(new Dictionary<string, string>
        {
            ["vnp_Version"] = "2.1.0", ["vnp_Command"] = "pay", ["vnp_TmnCode"] = tmnCode,
            ["vnp_Amount"] = ((long)(order.Amount * 100)).ToString(CultureInfo.InvariantCulture), ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = order.TxnRef, ["vnp_OrderInfo"] = info, ["vnp_OrderType"] = "other", ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = returnUrl, ["vnp_IpAddr"] = ip,
            ["vnp_CreateDate"] = order.CreatedAt.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = order.CreatedAt.AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
        });
        return $"{endpoint}?{query}&vnp_SecureHash={Sign(secret, query)}";
    }

    /// <summary>Chữ ký của các tham số cổng gửi về có đúng không</summary>
    public static bool Verify(string secret, IEnumerable<KeyValuePair<string, string>> values)
    {
        var all = values.ToDictionary(v => v.Key, v => v.Value);
        if (secret == "" || !all.TryGetValue("vnp_SecureHash", out var given)) return false;
        var query = Query(all.Where(v => v.Key.StartsWith("vnp_", StringComparison.Ordinal) && v.Key is not ("vnp_SecureHash" or "vnp_SecureHashType")));
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(secret, query)), Encoding.ASCII.GetBytes(given.ToLowerInvariant()));
    }
}
