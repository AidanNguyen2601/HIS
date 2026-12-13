using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

// ---------------- Tiêm chủng

/// <summary>Một mũi tiêm: khám sàng lọc trước, ghi đã tiêm sau. Không xóa, chỉ hủy kèm lý do.</summary>
public class Vaccination
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }
    [Required, StringLength(150)] public string Vaccine { get; set; } = string.Empty;
    public int DoseNo { get; set; } = 1;
    [Required, StringLength(50)] public string LotNo { get; set; } = string.Empty;
    public DateTime ExpiryDate { get; set; }
    /// <summary>Kết quả khám sàng lọc trước tiêm</summary>
    [Required, StringLength(1000)] public string ScreeningNote { get; set; } = string.Empty;
    /// <summary>Đủ điều kiện tiêm; không đủ thì là phiếu hoãn tiêm</summary>
    public bool Eligible { get; set; } = true;
    public DateTime ScreenedAt { get; set; }
    public int ScreenedById { get; set; }
    public AppUser? ScreenedBy { get; set; }
    public DateTime? GivenAt { get; set; }
    public int? GivenById { get; set; }
    public AppUser? GivenBy { get; set; }
    [StringLength(100)] public string? Site { get; set; }
    [StringLength(1000)] public string? Reaction { get; set; }
    public DateTime? NextDueDate { get; set; }
    public bool IsCancelled { get; set; }
    [StringLength(300)] public string? CancelReason { get; set; }
}

// ---------------- Truyền máu

public enum BloodGroup { APos, ANeg, BPos, BNeg, ABPos, ABNeg, OPos, ONeg }

public enum BloodComponent
{
    [Display(Name = "Máu toàn phần")] Whole,
    [Display(Name = "Khối hồng cầu")] RedCells,
    [Display(Name = "Huyết tương")] Plasma,
    [Display(Name = "Khối tiểu cầu")] Platelets
}

public enum BloodUnitStatus
{
    [Display(Name = "Trong kho")] InStock,
    [Display(Name = "Đã phát")] Issued,
    [Display(Name = "Đã truyền")] Transfused,
    [Display(Name = "Đã hủy bỏ")] Discarded
}

public class BloodUnit
{
    public int Id { get; set; }
    [Required, StringLength(40)] public string Code { get; set; } = string.Empty;
    public BloodComponent Component { get; set; }
    public BloodGroup Group { get; set; }
    public int VolumeMl { get; set; }
    public DateTime ExpiryDate { get; set; }
    [StringLength(150)] public string? Source { get; set; }
    public BloodUnitStatus Status { get; set; }
    public DateTime ReceivedAt { get; set; }
    [StringLength(300)] public string? DiscardReason { get; set; }
}

public class Transfusion
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public int BloodUnitId { get; set; }
    public BloodUnit? BloodUnit { get; set; }
    /// <summary>Kết quả phản ứng hòa hợp tại giường / phòng xét nghiệm</summary>
    [StringLength(300)] public string? Crossmatch { get; set; }
    public bool CrossmatchCompatible { get; set; }
    public DateTime IssuedAt { get; set; }
    public int IssuedById { get; set; }
    public AppUser? IssuedBy { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public int? NurseId { get; set; }
    public AppUser? Nurse { get; set; }
    /// <summary>Người thứ hai đối chiếu túi máu với người bệnh, khác người ghi</summary>
    public int? CheckerId { get; set; }
    public AppUser? Checker { get; set; }
    [StringLength(1000)] public string? Reaction { get; set; }
}

// ---------------- Quản lý kháng sinh

public enum AntibioticStatus
{
    [Display(Name = "Chờ duyệt")] Pending,
    [Display(Name = "Đã duyệt")] Approved,
    [Display(Name = "Từ chối")] Rejected
}

/// <summary>Yêu cầu duyệt kháng sinh nhóm cần phê duyệt, sinh ra khi kê đơn</summary>
public class AntibioticRequest
{
    public int Id { get; set; }
    public int PrescriptionId { get; set; }
    public Prescription? Prescription { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    [Required, StringLength(1000)] public string Indication { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public AntibioticStatus Status { get; set; }
    public int? ReviewedById { get; set; }
    public AppUser? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    [StringLength(500)] public string? ReviewNote { get; set; }
}

// ---------------- Thiết bị, tài sản

public enum EquipmentStatus
{
    [Display(Name = "Đang sử dụng")] InUse,
    [Display(Name = "Đang hỏng")] Broken,
    [Display(Name = "Đang sửa chữa")] Repairing,
    [Display(Name = "Đã thanh lý")] Retired
}

public enum EquipmentEventKind
{
    [Display(Name = "Bảo dưỡng")] Maintenance,
    [Display(Name = "Hiệu chuẩn, kiểm định")] Calibration,
    [Display(Name = "Báo hỏng")] Breakdown,
    [Display(Name = "Sửa chữa xong")] Repaired,
    [Display(Name = "Thanh lý")] Retirement
}

public class Equipment
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã thiết bị"), StringLength(40)][Display(Name = "Mã thiết bị")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập tên thiết bị"), StringLength(200)][Display(Name = "Tên thiết bị")] public string Name { get; set; } = string.Empty;
    [Display(Name = "Khoa sử dụng")] public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [StringLength(100)][Display(Name = "Model")] public string? Model { get; set; }
    [StringLength(100)][Display(Name = "Số máy (serial)")] public string? Serial { get; set; }
    [Display(Name = "Ngày đưa vào sử dụng")] public DateTime? PurchasedAt { get; set; }
    [Range(0, 1_000_000_000_000)][Display(Name = "Nguyên giá")] public decimal Cost { get; set; }
    [Display(Name = "Tình trạng")] public EquipmentStatus Status { get; set; }
    [Range(0, 120)][Display(Name = "Chu kỳ bảo dưỡng (tháng)")] public int MaintenanceMonths { get; set; }
    [Display(Name = "Hạn bảo dưỡng")] public DateTime? NextMaintenance { get; set; }
    [Range(0, 120)][Display(Name = "Chu kỳ hiệu chuẩn (tháng)")] public int CalibrationMonths { get; set; }
    [Display(Name = "Hạn hiệu chuẩn")] public DateTime? NextCalibration { get; set; }
}

public class EquipmentLog
{
    public int Id { get; set; }
    public int EquipmentId { get; set; }
    public Equipment? Equipment { get; set; }
    public EquipmentEventKind Kind { get; set; }
    public DateTime Date { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
    public decimal Cost { get; set; }
    public int CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
}
