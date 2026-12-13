using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

/// <summary>Chuyên khoa người bệnh chọn khi đặt lịch; phí khám lấy theo dịch vụ khám gắn với chuyên khoa</summary>
public class Specialty
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    public int ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Chuyên khoa và ảnh của bác sĩ, tách khỏi tài khoản để không phải nạp ảnh cùng người dùng</summary>
public class DoctorProfile
{
    /// <summary>Trùng mã người dùng</summary>
    public int Id { get; set; }
    public int? SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }
    public byte[]? Photo { get; set; }
    [StringLength(20)] public string? PhotoType { get; set; }
    /// <summary>Tăng mỗi lần đổi ảnh để trình duyệt và app tải lại</summary>
    public int PhotoVersion { get; set; }
}

public enum Coverage
{
    None = 0,
    [Display(Name = "BHYT")] Bhyt = 1,
    [Display(Name = "Bảo hiểm tư nhân")] Private = 2,
}

public enum PaymentOrderStatus
{
    [Display(Name = "Chờ thanh toán")] Pending = 0,
    [Display(Name = "Đã thanh toán")] Paid = 1,
    [Display(Name = "Không thành công")] Failed = 2,
    [Display(Name = "Đã hoàn tiền")] Refunded = 3,
}

/// <summary>Một lần thanh toán phí khám qua cổng trực tuyến</summary>
public class PaymentOrder
{
    public int Id { get; set; }
    [Required, StringLength(40)] public string TxnRef { get; set; } = string.Empty;
    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }
    public decimal Amount { get; set; }
    [StringLength(20)] public string Gateway { get; set; } = string.Empty;
    public PaymentOrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PaidAt { get; set; }
    [StringLength(50)] public string? GatewayNo { get; set; }
    [StringLength(10)] public string? ResponseCode { get; set; }
    /// <summary>Phiếu thu đã tạo trên hồ sơ khi người bệnh đến khám</summary>
    public int? PaymentId { get; set; }
    public Payment? Payment { get; set; }
}
