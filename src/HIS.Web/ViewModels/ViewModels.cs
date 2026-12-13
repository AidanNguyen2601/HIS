using System.ComponentModel.DataAnnotations;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.ViewModels;

public class LoginViewModel
{
    [Display(Name = "Mã xác thực (nếu đã bật)")]
    public string? Code { get; set; }
    [Required(ErrorMessage = "Nhập tên đăng nhập")][Display(Name = "Tên đăng nhập")] public string Username { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập mật khẩu")][DataType(DataType.Password)][Display(Name = "Mật khẩu")] public string Password { get; set; } = string.Empty;
    public string? ReturnUrl { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại")][DataType(DataType.Password)][Display(Name = "Mật khẩu hiện tại")] public string CurrentPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập mật khẩu mới")][StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự")][DataType(DataType.Password)][Display(Name = "Mật khẩu mới")] public string NewPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập lại mật khẩu mới")][Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp")][DataType(DataType.Password)][Display(Name = "Nhập lại mật khẩu mới")] public string ConfirmPassword { get; set; } = string.Empty;
}

public class UserFormViewModel
{
    [Display(Name = "Gỡ xác thực 2 lớp (mất điện thoại)")]
    public bool ResetTwoFactor { get; set; }
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập tên đăng nhập"), StringLength(50)][RegularExpression("^[a-zA-Z0-9_.]+$", ErrorMessage = "Chỉ dùng chữ không dấu, số, dấu chấm, gạch dưới")][Display(Name = "Tên đăng nhập")] public string Username { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập họ tên"), StringLength(150)][Display(Name = "Họ và tên")] public string FullName { get; set; } = string.Empty;
    [Required][Display(Name = "Vai trò")] public string Role { get; set; } = AppRoles.Doctor;
    [StringLength(30)][Display(Name = "Chức danh")] public string? Title { get; set; }
    [StringLength(30)][Display(Name = "Mã CCHN / mã bác sĩ")] public string? PractitionerCode { get; set; }
    [Display(Name = "Khoa / phòng")] public int? DepartmentId { get; set; }
    [StringLength(20)][Display(Name = "Điện thoại")] public string? Phone { get; set; }
    [Display(Name = "Đang hoạt động")] public bool IsActive { get; set; } = true;
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự")][DataType(DataType.Password)][Display(Name = "Mật khẩu (để trống nếu không đổi)")] public string? Password { get; set; }
}

/// <summary>Form tiếp đón: thông tin hành chính + đăng ký khám</summary>
public class ReceptionViewModel
{
    /// <summary>Lịch hẹn đang được tiếp đón</summary>
    public int? AppointmentId { get; set; }
    public Patient Patient { get; set; } = new() { DateOfBirth = new DateTime(1990, 1, 1) };
    [Display(Name = "Đối tượng")] public PatientCategory Category { get; set; } = PatientCategory.Bhyt;
    [Display(Name = "Số thẻ BHYT")] public string? CardNo { get; set; }
    [Display(Name = "Nơi ĐKKCB ban đầu")] public string? CardFacility { get; set; }
    [Display(Name = "Giá trị từ")] public DateTime? CardFrom { get; set; }
    [Display(Name = "Giá trị đến")] public DateTime? CardTo { get; set; }
    [Display(Name = "Đúng tuyến (đúng nơi ĐK / có giấy chuyển tuyến)")] public bool IsRightRoute { get; set; } = true;
    [Display(Name = "Nơi chuyển đến (mã CSKCB)")] public string? ReferralFrom { get; set; }
    [Display(Name = "Cấp cứu")] public bool IsEmergency { get; set; }
    [Display(Name = "Phòng khám")] public int ExamRoomId { get; set; }
    [Display(Name = "Dịch vụ khám")] public int ExamServiceId { get; set; }
    [Display(Name = "Lý do đến khám")] public string? Reason { get; set; }
}

public class VitalInput
{
    public bool OnOxygen { get; set; }
    public bool ReducedConsciousness { get; set; }
    public int? Pulse { get; set; }
    public decimal? Temperature { get; set; }
    public int? Systolic { get; set; }
    public int? Diastolic { get; set; }
    public int? RespiratoryRate { get; set; }
    public int? SpO2 { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Height { get; set; }
}

public class RxLine
{
    public int DrugId { get; set; }
    public decimal Quantity { get; set; }
    public string? Dosage { get; set; }
}

/// <summary>Toàn bộ dữ liệu bệnh án một hồ sơ (dùng cho màn hình khám / điều trị)</summary>
public class EncounterWorkspace
{
    public List<HIS.Web.Services.ClinicalAlert> Alerts { get; set; } = new();
    public Encounter Encounter { get; set; } = null!;
    public List<VitalSign> Vitals { get; set; } = new();
    public List<ServiceOrder> Orders { get; set; } = new();
    public List<Prescription> Prescriptions { get; set; } = new();
    public List<TreatmentNote> Notes { get; set; } = new();
    public List<BedAssignment> Beds { get; set; } = new();
    public List<DepartmentTransfer> Transfers { get; set; } = new();
    public List<Encounter> History { get; set; } = new();
    public List<ServiceItem> Services { get; set; } = new();
    public List<Drug> Drugs { get; set; } = new();
    public Dictionary<int, decimal> DrugStock { get; set; } = new();
    public List<Department> InpatientDepartments { get; set; } = new();
    public List<Bed> FreeBeds { get; set; } = new();
    public BillTotals? Bill { get; set; }
    /// <summary>Cảnh báo an toàn thuốc chờ bác sĩ xác nhận</summary>
    public List<string> RxWarnings { get; set; } = new();
    public List<RxLine> PendingRx { get; set; } = new();
    public int PendingRxDays { get; set; } = 5;
    public string? PendingRxNote { get; set; }
    public bool CanEdit { get; set; }
    public List<EncounterSignature> Signatures { get; set; } = new();
    /// <summary>null = chưa ký; false = nội dung khác bản đã ký</summary>
    public bool? SignatureIntact { get; set; }
    public bool CanSign { get; set; }
}

public class DashboardViewModel
{
    public int ReceivedToday { get; set; }
    public int Waiting { get; set; }
    public int InExam { get; set; }
    public int Inpatients { get; set; }
    public int BedsTotal { get; set; }
    public int BedsOccupied { get; set; }
    public int PendingCls { get; set; }
    public int PendingRx { get; set; }
    public int AwaitingPayment { get; set; }
    public decimal CollectedToday { get; set; }
    public decimal RevenueMonth { get; set; }
    public decimal InsuranceMonth { get; set; }
    public int NearExpiryLots { get; set; }
    public int LowStockDrugs { get; set; }
    public List<(string Label, int Count)> ByRoom { get; set; } = new();
    public List<(string Label, decimal Value)> Last7Days { get; set; } = new();
    public List<(string Label, int Count)> TopIcd { get; set; } = new();
}

/// <summary>Bộ chọn chuyên khoa, bác sĩ, khung giờ (Views/Shared/_SpecialtyPicker.cshtml)</summary>
public record SpecialtyPicker(List<HIS.Web.Services.SpecialtyChoice> Specialties, int Days);

/// <summary>Cấu hình bộ chọn bác sĩ, ngày, khung giờ (Views/Shared/_SlotPicker.cshtml)</summary>
public record SlotPicker(string TimeLabel, string Column, int Days, bool DoctorOptional = false, string SlotsClass = "col-12");
