using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

public enum AppointmentStatus
{
    [Display(Name = "Đã đặt")] Booked = 1,
    [Display(Name = "Đã đến")] Arrived = 2,
    [Display(Name = "Đã hủy")] Cancelled = 9
}

public class Appointment
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int? PatientId { get; set; }
    public Patient? Patient { get; set; }
    [Required, StringLength(150)] public string FullName { get; set; } = string.Empty;
    [Required, StringLength(20)] public string Phone { get; set; } = string.Empty;
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    /// <summary>Bác sĩ người bệnh chọn; để trống khi chỉ đặt theo phòng khám</summary>
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    /// <summary>Dịch vụ khám tính phí, chốt lúc đặt theo chuyên khoa của bác sĩ; trống thì không có bước thanh toán</summary>
    public int? ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    [StringLength(32)] public string? PayToken { get; set; }
    public Coverage Coverage { get; set; }
    [StringLength(15)] public string? InsuranceCardNo { get; set; }
    [StringLength(100)] public string? InsurerName { get; set; }
    [StringLength(50)] public string? PolicyNo { get; set; }
    public DateTime ScheduledAt { get; set; }
    [StringLength(500)] public string? Reason { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;
    public int? EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    [StringLength(300)] public string? CancelReason { get; set; }
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? RemindedAt { get; set; }
    public int ReminderAttempts { get; set; }
}

/// <summary>Ngày không nhận lịch hẹn: bác sĩ nghỉ, hoặc cả bệnh viện nghỉ lễ khi <see cref="DoctorId"/> để trống</summary>
public class DayOff
{
    public int Id { get; set; }
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    [StringLength(200)] public string? Reason { get; set; }
}

/// <summary>Ca khám lặp lại hằng tuần của bác sĩ tại một phòng khám; lịch hẹn theo bác sĩ lấy khung giờ từ đây</summary>
public class DoctorSchedule
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public DayOfWeek Weekday { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

/// <summary>Một lần gọi số ở phòng khám; màn hình chờ hiển thị lần gọi mới nhất của mỗi phòng</summary>
public class QueueCall
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public DateTime CalledAt { get; set; } = DateTime.Now;
    public int? CalledById { get; set; }
    public AppUser? CalledBy { get; set; }
}

public enum SurgeryStatus
{
    [Display(Name = "Đã lên lịch")] Scheduled = 1,
    [Display(Name = "Đang thực hiện")] InProgress = 2,
    [Display(Name = "Hoàn thành")] Completed = 3,
    [Display(Name = "Đã hủy")] Cancelled = 9
}

public enum SurgeryRole
{
    [Display(Name = "Phẫu thuật viên chính")] Surgeon = 1,
    [Display(Name = "Phụ mổ")] Assistant = 2,
    [Display(Name = "Gây mê")] Anesthetist = 3,
    [Display(Name = "Điều dưỡng dụng cụ")] ScrubNurse = 4,
    [Display(Name = "Điều dưỡng vòng ngoài")] CirculatingNurse = 5
}

/// <summary>Ca phẫu thuật / thủ thuật, gắn với một chỉ định nhóm Thủ thuật – phẫu thuật (viện phí tính theo chỉ định)</summary>
public class Surgery
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public int ServiceOrderItemId { get; set; }
    public ServiceOrderItem? ServiceOrderItem { get; set; }
    public int OperatingRoomId { get; set; }
    public Room? OperatingRoom { get; set; }
    public DateTime ScheduledAt { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public SurgeryStatus Status { get; set; } = SurgeryStatus.Scheduled;
    [StringLength(100)] public string? AnesthesiaMethod { get; set; }
    [StringLength(500)] public string? PreDiagnosis { get; set; }
    [StringLength(500)] public string? PostDiagnosis { get; set; }
    /// <summary>Tường trình phẫu thuật / thủ thuật</summary>
    [StringLength(4000)] public string? Report { get; set; }
    [StringLength(1000)] public string? Complications { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public List<SurgeryMember> Members { get; set; } = new();
}

public class SurgeryMember
{
    public int Id { get; set; }
    public int SurgeryId { get; set; }
    public Surgery? Surgery { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    public SurgeryRole Role { get; set; }
}

/// <summary>Hợp đồng theo kết quả đấu thầu: khi nhập kho không được vượt đơn giá và số lượng trúng thầu</summary>
public class TenderContract
{
    public int Id { get; set; }
    [Required, StringLength(50)] public string Number { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    /// <summary>Số quyết định phê duyệt kết quả lựa chọn nhà thầu</summary>
    [StringLength(100)] public string? DecisionNo { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public List<TenderItem> Items { get; set; } = new();
}

public class TenderItem
{
    public int Id { get; set; }
    public int TenderContractId { get; set; }
    public TenderContract? TenderContract { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
