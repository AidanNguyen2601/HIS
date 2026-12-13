using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Lỗi nghiệp vụ: hiển thị thông báo cho người dùng, không phải lỗi hệ thống</summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
}

/// <summary>Cấu hình bệnh viện & chính sách BHYT (appsettings.json → "His")</summary>
public class HisSettings
{
    public string HospitalName { get; set; } = "Bệnh viện Đa khoa Demo";
    /// <summary>Cơ quan chủ quản in ở đầu biểu mẫu</summary>
    public string Authority { get; set; } = "SỞ Y TẾ TP. HỒ CHÍ MINH";
    /// <summary>Mã cơ sở KCB – MA_CSKCB</summary>
    public string HospitalCode { get; set; } = "79999";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>Mã tỉnh nơi đặt bệnh viện (2 số)</summary>
    public string Province { get; set; } = "79";
    /// <summary>Mức lương cơ sở (từ 01/7/2026: 2.530.000 đ theo NĐ 161/2026/NĐ-CP)</summary>
    public decimal BaseSalary { get; set; } = 2_530_000;
    /// <summary>Chi phí một lần KCB thấp hơn tỷ lệ này của lương cơ sở → BHYT trả 100%</summary>
    public decimal LowCostThresholdPct { get; set; } = 15;
    /// <summary>Tỷ lệ hưởng khi không đúng tuyến – nội trú (% của mức hưởng)</summary>
    public decimal OffRouteInpatientRatePct { get; set; } = 100;
    /// <summary>Tỷ lệ hưởng khi không đúng tuyến – ngoại trú (% của mức hưởng)</summary>
    public decimal OffRouteOutpatientRatePct { get; set; } = 0;
    /// <summary>Cảnh báo thuốc cận hạn dùng trong số ngày này</summary>
    public int NearExpiryDays { get; set; } = 90;
    /// <summary>Lịch hẹn: độ dài một khung giờ (phút) và số lịch tối đa mỗi phòng trong một khung</summary>
    public int AppointmentSlotMinutes { get; set; } = 30;
    public int AppointmentSlotCapacity { get; set; } = 4;
    /// <summary>Tài khoản nhận chuyển khoản để tạo mã VietQR (để trống = không hiện mã)</summary>
    public string BankBin { get; set; } = "";
    public string BankAccountNo { get; set; } = "";
    public string BankAccountName { get; set; } = "";
    /// <summary>Mã website và chuỗi bí mật VNPay cấp cho bệnh viện; để trống = chưa nối VNPay</summary>
    public string VnPayTmnCode { get; set; } = "";
    public string VnPayHashSecret { get; set; } = "";
    public string VnPayUrl { get; set; } = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    /// <summary>Cổng giả lập để chạy thử (không trừ tiền); không bật ở máy chủ thật</summary>
    public bool PaymentSimulator { get; set; }
    /// <summary>Khóa cho máy xét nghiệm / PACS gọi API (để trống = tắt API)</summary>
    public string IntegrationApiKey { get; set; } = "";
    /// <summary>Kiosk lấy số ở sảnh tiếp đón (không cần đăng nhập)</summary>
    public bool KioskEnabled { get; set; }
    /// <summary>Trang đặt lịch khám trực tuyến (không cần đăng nhập)</summary>
    public bool OnlineBookingEnabled { get; set; }
    /// <summary>Nhắc lịch hẹn qua cổng tin nhắn (Alerts:SmsWebhookUrl)</summary>
    public bool SmsReminders { get; set; }
    /// <summary>Thư mục ghi DICOM Modality Worklist (để trống = tắt)</summary>
    public string WorklistPath { get; set; } = "";
    /// <summary>Mẫu địa chỉ xem ảnh trên PACS, {accession} được thay bằng số chỉ định</summary>
    public string PacsViewerUrl { get; set; } = "";
    /// <summary>Bật cổng người bệnh (/Portal). Mặc định tắt.</summary>
    public bool PortalEnabled { get; set; }
    /// <summary>Khóa đọc API FHIR (để trống = tắt)</summary>
    public string FhirApiKey { get; set; } = "";
    /// <summary>Vai trò được xuất danh sách ra Excel, cách nhau bằng dấu phẩy; để trống = mặc định</summary>
    public string ExportRoles { get; set; } = "";
    /// <summary>Mặc định: quản lý và các bộ phận làm sổ sách; không gồm các vai trò tiếp xúc trực tiếp người bệnh</summary>
    private const string DefaultExportRoles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Pharmacist + "," + AppRoles.Cashier + "," + AppRoles.Insurance;
    public bool CanExport(System.Security.Claims.ClaimsPrincipal user) => (string.IsNullOrWhiteSpace(ExportRoles) ? DefaultExportRoles : ExportRoles)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(user.IsInRole);
    public decimal LowCostThreshold => Math.Round(BaseSalary * LowCostThresholdPct / 100, 0);
}

/// <summary>Quy tắc thẻ BHYT: 15 ký tự = 2 chữ mã đối tượng + 1 số mức hưởng + 2 số mã tỉnh + 10 số</summary>
public static class BhytCard
{
    private static readonly Regex Pattern = new("^[A-Z]{2}[1-5][0-9]{12}$", RegexOptions.Compiled);
    public static bool IsValidFormat(string? cardNo) => cardNo != null && Pattern.IsMatch(cardNo);

    /// <summary>Mức hưởng theo ký tự thứ 3 của mã thẻ</summary>
    public static decimal BenefitPct(string cardNo) => cardNo.Length < 3 ? 0 : cardNo[2] switch
    {
        '1' => 100, '2' => 100, '3' => 95, '4' => 80, '5' => 100, _ => 0
    };

    public static string BenefitText(string cardNo) => cardNo.Length < 3 ? "" : cardNo[2] switch
    {
        '1' => "Mức 1 – 100% (không áp trần)",
        '2' => "Mức 2 – 100%",
        '3' => "Mức 3 – 95%",
        '4' => "Mức 4 – 80%",
        '5' => "Mức 5 – 100% (kể cả ngoài phạm vi)",
        _ => ""
    };
}

public static class DbLocks
{
    /// <summary>
    /// Xếp hàng các giao dịch cùng khóa (pg advisory lock), tự nhả khi commit / rollback.
    /// Dùng trước bước "đọc để kiểm tra rồi mới thêm dòng" mà ràng buộc trong CSDL không bảo vệ được.
    /// </summary>
    public static Task LockAsync(this HisDbContext db, string key) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))");
}

/// <summary>Sinh số chứng từ dạng PREFIX + yyMM + "-" + 4 chữ số, tăng dần theo tháng</summary>
public static class DocNumbers
{
    public static async Task<string> NextAsync(HisDbContext db, IQueryable<string> existing, string prefix, DateTime date)
    {
        var head = $"{prefix}{date:yyMM}-";
        await db.LockAsync("number:" + head);
        var numbers = await existing.Where(n => n.StartsWith(head)).ToListAsync();
        var max = numbers.Select(n => int.TryParse(n[head.Length..], out var k) ? k : 0).DefaultIfEmpty(0).Max();
        return $"{head}{max + 1:0000}";
    }

    /// <summary>Mã liên kết hồ sơ (MA_LK): yyMMdd + 4 chữ số theo ngày</summary>
    public static async Task<string> NextEncounterAsync(HisDbContext db, DateTime date)
    {
        var head = date.ToString("yyMMdd");
        await db.LockAsync("number:encounter");
        var numbers = await db.Encounters.Where(e => e.Number.StartsWith(head)).Select(e => e.Number).ToListAsync();
        var max = numbers.Select(n => int.TryParse(n[head.Length..], out var k) ? k : 0).DefaultIfEmpty(0).Max();
        return $"{head}{max + 1:0000}";
    }

    /// <summary>Mã bệnh nhân: BN + yy + 6 chữ số</summary>
    public static async Task<string> NextPatientAsync(HisDbContext db, DateTime date)
    {
        var head = $"BN{date:yy}";
        await db.LockAsync("number:patient");
        var numbers = await db.Patients.IgnoreQueryFilters().Where(p => p.Code.StartsWith(head)).Select(p => p.Code).ToListAsync();
        var max = numbers.Select(n => int.TryParse(n[head.Length..], out var k) ? k : 0).DefaultIfEmpty(0).Max();
        return $"{head}{max + 1:000000}";
    }
}

/// <summary>Người dùng hiện tại (dùng trong service)</summary>
public class CurrentUser
{
    private readonly IHttpContextAccessor _http;
    public CurrentUser(IHttpContextAccessor http) => _http = http;
    public int? Id => _http.HttpContext?.User.Identity?.IsAuthenticated == true && _http.HttpContext.User.GetUserId() is > 0 and var id ? id : null;
    public string Name => _http.HttpContext?.User.GetFullName() ?? "Hệ thống";
    public string? Username => _http.HttpContext?.User.Identity?.Name;
    public string? Ip => _http.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

/// <summary>Ghi nhật ký truy cập hồ sơ bệnh án và thao tác quan trọng</summary>
public class AuditService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    public AuditService(HisDbContext db, CurrentUser me) { _db = db; _me = me; }

    public async Task LogAsync(string action, string? entity = null, int? entityId = null, int? patientId = null, string? detail = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            At = DateTime.Now, UserId = _me.Id, Username = _me.Username, Action = action, Entity = entity, EntityId = entityId,
            PatientId = patientId, Detail = detail is { Length: > 1000 } ? detail[..1000] : detail, Ip = _me.Ip
        });
        await _db.SaveChangesAsync();
    }
}

/// <summary>Tìm kiếm không phân biệt hoa thường trên PostgreSQL (ILIKE)</summary>
public static class Search
{
    public static string Pattern(string keyword) => "%" + keyword.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
