using static HIS.Web.Infrastructure.Lang;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HIS.Web.Models.Entities;

// =====================================================================
//  ENUMS
// =====================================================================
public enum Gender
{
    [Display(Name = "Nam")] Male = 1,
    [Display(Name = "Nữ")] Female = 2,
    [Display(Name = "Chưa xác định")] Unknown = 3
}

public enum PatientCategory
{
    [Display(Name = "BHYT")] Bhyt = 1,
    [Display(Name = "Thu phí")] Fee = 2
}

/// <summary>Loại hình KCB – giá trị = MA_LOAI_KCB trong XML1</summary>
public enum EncounterType
{
    [Display(Name = "Khám bệnh")] Outpatient = 1,
    [Display(Name = "Điều trị nội trú")] Inpatient = 3
}

public enum EncounterStatus
{
    [Display(Name = "Chờ khám")] Waiting = 1,
    [Display(Name = "Đang khám")] InExam = 2,
    [Display(Name = "Khám xong – chờ thanh toán")] ExamDone = 3,
    [Display(Name = "Đang điều trị nội trú")] Admitted = 4,
    [Display(Name = "Đã ra viện – chờ thanh toán")] Discharged = 5,
    [Display(Name = "Đã thanh toán")] Settled = 6,
    [Display(Name = "Đã hủy")] Cancelled = 9
}

/// <summary>Kết quả điều trị – KET_QUA_DTRI</summary>
public enum TreatmentResult
{
    [Display(Name = "Khỏi")] Cured = 1,
    [Display(Name = "Đỡ")] Improved = 2,
    [Display(Name = "Không thay đổi")] Unchanged = 3,
    [Display(Name = "Nặng hơn")] Worse = 4,
    [Display(Name = "Tử vong")] Died = 5
}

/// <summary>Tình trạng ra viện – MA_LOAI_RV</summary>
public enum DischargeType
{
    [Display(Name = "Ra viện / cấp toa về")] Normal = 1,
    [Display(Name = "Chuyển tuyến theo chuyên môn")] Transfer = 2,
    [Display(Name = "Trốn viện")] Escaped = 3,
    [Display(Name = "Xin ra viện")] Requested = 4,
    [Display(Name = "Chuyển tuyến theo yêu cầu người bệnh")] TransferByRequest = 5
}

/// <summary>Nhóm dịch vụ – giá trị = MA_NHOM trong XML3 (QĐ 130/4750/3176)</summary>
public enum ServiceGroup
{
    [Display(Name = "Xét nghiệm")] Lab = 1,
    [Display(Name = "Chẩn đoán hình ảnh")] Imaging = 2,
    [Display(Name = "Thăm dò chức năng")] Functional = 3,
    [Display(Name = "Thủ thuật, phẫu thuật")] Procedure = 8,
    [Display(Name = "Vận chuyển")] Transport = 12,
    [Display(Name = "Khám bệnh")] Exam = 13,
    [Display(Name = "Ngày giường")] BedDay = 15
}

public enum DepartmentType
{
    [Display(Name = "Khoa khám bệnh")] Outpatient = 1,
    [Display(Name = "Cấp cứu")] Emergency = 2,
    [Display(Name = "Khoa lâm sàng")] Clinical = 3,
    [Display(Name = "Cận lâm sàng")] Paraclinical = 4,
    [Display(Name = "Khoa dược")] Pharmacy = 5,
    [Display(Name = "Phòng chức năng")] Administrative = 6
}

public enum RoomType
{
    [Display(Name = "Phòng khám")] Clinic = 1,
    [Display(Name = "Buồng bệnh")] Ward = 2,
    [Display(Name = "Phòng xét nghiệm")] Lab = 3,
    [Display(Name = "Phòng CĐHA / TDCN")] Imaging = 4,
    [Display(Name = "Phòng mổ / thủ thuật")] Operating = 5,
    [Display(Name = "Khác")] Other = 9
}

public enum OrderItemStatus
{
    [Display(Name = "Đã chỉ định")] Ordered = 1,
    [Display(Name = "Đang thực hiện")] InProgress = 2,
    [Display(Name = "Có kết quả")] Completed = 3,
    [Display(Name = "Đã hủy")] Cancelled = 9
}

public enum PrescriptionType
{
    [Display(Name = "Đơn ngoại trú")] Outpatient = 1,
    [Display(Name = "Y lệnh thuốc nội trú")] Inpatient = 2
}

public enum PrescriptionStatus
{
    [Display(Name = "Chờ cấp phát")] Pending = 1,
    [Display(Name = "Đã cấp phát")] Dispensed = 2,
    [Display(Name = "Đã hủy")] Cancelled = 9
}

public enum WarehouseType
{
    [Display(Name = "Kho chính")] Main = 1,
    [Display(Name = "Kho cấp phát ngoại trú")] Outpatient = 2,
    [Display(Name = "Kho cấp phát nội trú")] Inpatient = 3
}

public enum StockTxType
{
    [Display(Name = "Nhập nhà cung cấp")] Receipt = 1,
    [Display(Name = "Xuất chuyển kho")] TransferOut = 2,
    [Display(Name = "Nhập chuyển kho")] TransferIn = 3,
    [Display(Name = "Cấp phát ngoại trú")] DispenseOutpatient = 4,
    [Display(Name = "Cấp phát nội trú")] DispenseInpatient = 5,
    [Display(Name = "Kiểm kê điều chỉnh")] Adjust = 6,
    [Display(Name = "Xuất hủy")] Disposal = 7,
    [Display(Name = "Xuất vật tư cho người bệnh")] Consume = 8,
    [Display(Name = "Hoàn trả vật tư")] ConsumeReturn = 9,
    [Display(Name = "Xuất cho khoa (tủ trực)")] DepartmentIssue = 10,
    [Display(Name = "Khoa hoàn trả")] DepartmentReturn = 11
}

public enum ChargeSource
{
    [Display(Name = "Dịch vụ")] Service = 1,
    [Display(Name = "Thuốc")] Drug = 2,
    [Display(Name = "Ngày giường")] Bed = 3,
    [Display(Name = "Vật tư y tế")] Supply = 4
}

public enum PaymentKind
{
    [Display(Name = "Tạm ứng")] Deposit = 1,
    [Display(Name = "Thu trước dịch vụ")] Prepayment = 2,
    [Display(Name = "Thanh toán ra viện")] Settlement = 3,
    [Display(Name = "Hoàn trả")] Refund = 4
}

public enum PaymentMethod
{
    [Display(Name = "Tiền mặt")] Cash = 1,
    [Display(Name = "Thẻ ngân hàng")] Card = 2,
    [Display(Name = "Chuyển khoản / QR")] Transfer = 3
}

public enum InteractionSeverity
{
    [Display(Name = "Nhẹ")] Minor = 1,
    [Display(Name = "Trung bình")] Moderate = 2,
    [Display(Name = "Nghiêm trọng")] Major = 3
}

// =====================================================================
//  PHÂN QUYỀN
// =====================================================================
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Director = "Director";
    public const string Receptionist = "Receptionist";
    public const string Doctor = "Doctor";
    public const string Nurse = "Nurse";
    public const string LabTech = "LabTech";
    public const string ImagingTech = "ImagingTech";
    public const string Pharmacist = "Pharmacist";
    public const string Cashier = "Cashier";
    public const string Insurance = "Insurance";

    public const string Managers = Admin + "," + Director;
    public const string Clinical = Admin + "," + Director + "," + Doctor + "," + Nurse;
    public const string Reception = Admin + "," + Director + "," + Receptionist + "," + Nurse + "," + Doctor;
    public const string Paraclinical = Admin + "," + LabTech + "," + ImagingTech;
    public const string Pharmacy = Admin + "," + Director + "," + Pharmacist;
    public const string Finance = Admin + "," + Director + "," + Cashier + "," + Insurance;
    /// <summary>Được xem hồ sơ bệnh án</summary>
    public const string MedicalRecord = Admin + "," + Director + "," + Doctor + "," + Nurse + "," + LabTech + "," + ImagingTech + "," + Insurance;

    public static readonly string[] All = { Admin, Director, Receptionist, Doctor, Nurse, LabTech, ImagingTech, Pharmacist, Cashier, Insurance };

    /// <summary>Tên vai trò theo ngôn ngữ đang xem</summary>
    public static string DisplayName(string role) => HIS.Web.Infrastructure.Lang.L(VietnameseName(role));

    /// <summary>Tên tiếng Việt, dùng khi ghi nhật ký</summary>
    public static string VietnameseName(string role) => role switch
    {
        Admin => "Quản trị hệ thống",
        Director => "Ban giám đốc",
        Receptionist => "Tiếp đón",
        Doctor => "Bác sĩ",
        Nurse => "Điều dưỡng",
        LabTech => "Kỹ thuật viên xét nghiệm",
        ImagingTech => "Kỹ thuật viên CĐHA",
        Pharmacist => "Dược sĩ",
        Cashier => "Thu ngân",
        Insurance => "Giám định BHYT",
        _ => role
    };
}

// =====================================================================
//  DANH MỤC
// =====================================================================
public class Department
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã khoa"), StringLength(20)][Display(Name = "Mã khoa (MA_KHOA)")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập tên khoa"), StringLength(150)][Display(Name = "Tên khoa / phòng")] public string Name { get; set; } = string.Empty;
    [Display(Name = "Loại")] public DepartmentType Type { get; set; } = DepartmentType.Clinical;
    [Display(Name = "Có giường bệnh")] public bool HasBeds { get; set; }
    [Display(Name = "Đang hoạt động")] public bool IsActive { get; set; } = true;
}

public class Room
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã phòng"), StringLength(20)][Display(Name = "Mã phòng")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập tên phòng"), StringLength(150)][Display(Name = "Tên phòng")] public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Chọn khoa")][Display(Name = "Khoa")] public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [Display(Name = "Loại phòng")] public RoomType Type { get; set; } = RoomType.Clinic;
    [Display(Name = "Đang hoạt động")] public bool IsActive { get; set; } = true;
}

public class Bed
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã giường"), StringLength(20)][Display(Name = "Mã giường")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Chọn buồng")][Display(Name = "Buồng bệnh")] public int? RoomId { get; set; }
    public Room? Room { get; set; }
    /// <summary>Dịch vụ ngày giường tính tiền cho giường này</summary>
    [Required(ErrorMessage = "Chọn loại giường")][Display(Name = "Loại giường (dịch vụ ngày giường)")] public int? ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    [Display(Name = "Đang sử dụng")] public bool IsActive { get; set; } = true;
}

public class AppUser
{
    public int Id { get; set; }
    [Required, StringLength(50)] public string Username { get; set; } = string.Empty;
    [Required, StringLength(150)] public string FullName { get; set; } = string.Empty;
    [Required] public string PasswordHash { get; set; } = string.Empty;
    [Required, StringLength(30)] public string Role { get; set; } = AppRoles.Doctor;
    /// <summary>Chức danh: BS.CKI, ThS.BS, ĐD, KTV, DS…</summary>
    [StringLength(30)] public string? Title { get; set; }
    /// <summary>Mã chứng chỉ hành nghề / mã bác sĩ – MA_BAC_SI trong XML</summary>
    [StringLength(30)] public string? PractitionerCode { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [StringLength(20)] public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }
    /// <summary>Số lần nhập sai liên tiếp; đủ ngưỡng thì khóa tạm đến LockedUntil</summary>
    public int FailedCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public bool MustChangePassword { get; set; }
    /// <summary>Khóa bí mật xác thực 2 lớp (base32); null = chưa bật</summary>
    /// <summary>Khóa xác thực 2 lớp đã mã hóa (SecretProtector)</summary>
    [StringLength(600)] public string? TotpSecret { get; set; }
    /// <summary>Bước thời gian của mã đã dùng gần nhất, chống dùng lại mã</summary>
    public long TotpLastStep { get; set; }
    /// <summary>Đổi giá trị này thì mọi phiên đăng nhập cũ hết hiệu lực</summary>
    [StringLength(40)] public string SecurityStamp { get; set; } = string.Empty;
    [NotMapped] public string DisplayName => string.IsNullOrEmpty(Title) ? FullName : $"{Title} {FullName}";
}

/// <summary>Truy cập khẩn cấp: bác sĩ / điều dưỡng mở bệnh án ngoài phạm vi khoa, có lý do và thời hạn</summary>
public class EmergencyAccess
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    public DateTime At { get; set; } = DateTime.Now;
    public DateTime ExpiresAt { get; set; }
}

/// <summary>Danh mục bệnh tật ICD-10</summary>
public class Icd10
{
    public int Id { get; set; }
    [Required, StringLength(10)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(300)] public string Name { get; set; } = string.Empty;
    [StringLength(100)] public string? Chapter { get; set; }
}

/// <summary>Dịch vụ kỹ thuật, khám bệnh, ngày giường</summary>
public class ServiceItem
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã dịch vụ"), StringLength(50)][Display(Name = "Mã dịch vụ (MA_DICH_VU)")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập tên dịch vụ"), StringLength(300)][Display(Name = "Tên dịch vụ")] public string Name { get; set; } = string.Empty;
    [Display(Name = "Nhóm")] public ServiceGroup Group { get; set; } = ServiceGroup.Lab;
    [StringLength(30)][Display(Name = "Đơn vị tính")] public string Unit { get; set; } = "Lần";
    [Range(0, 1_000_000_000)][Display(Name = "Giá BHYT")] public decimal BhytPrice { get; set; }
    [Range(0, 1_000_000_000)][Display(Name = "Giá thu phí")] public decimal FeePrice { get; set; }
    [Display(Name = "Thuộc danh mục BHYT")] public bool IsBhyt { get; set; } = true;
    [Display(Name = "Khoa thực hiện")] public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [Display(Name = "Đang áp dụng")] public bool IsActive { get; set; } = true;
    public List<LabParameter> Parameters { get; set; } = new();
}

/// <summary>Chỉ số xét nghiệm – MA_CHI_SO trong XML4</summary>
public class LabParameter
{
    public int Id { get; set; }
    public int ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    [Required, StringLength(30)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    [StringLength(30)] public string? Unit { get; set; }
    public decimal? RefLow { get; set; }
    public decimal? RefHigh { get; set; }
    /// <summary>Giá trị tham chiếu dạng chữ (VD: Âm tính)</summary>
    [StringLength(100)] public string? RefText { get; set; }
    public int SortOrder { get; set; }
    [NotMapped] public string RefDisplay => RefText ?? (RefLow.HasValue && RefHigh.HasValue ? $"{RefLow:0.###} – {RefHigh:0.###}" : RefHigh.HasValue ? $"< {RefHigh:0.###}" : RefLow.HasValue ? $"> {RefLow:0.###}" : "");
}

public class Drug
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập mã thuốc"), StringLength(50)][Display(Name = "Mã thuốc")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập tên thuốc"), StringLength(200)][Display(Name = "Tên thuốc")] public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập hoạt chất"), StringLength(200)][Display(Name = "Hoạt chất")] public string ActiveIngredient { get; set; } = string.Empty;
    [StringLength(100)][Display(Name = "Hàm lượng")] public string? Strength { get; set; }
    [Required, StringLength(30)][Display(Name = "Đơn vị tính")] public string Unit { get; set; } = "Viên";
    [StringLength(50)][Display(Name = "Đường dùng")] public string Route { get; set; } = "Uống";
    [StringLength(50)][Display(Name = "Số đăng ký")] public string? RegistrationNo { get; set; }
    [StringLength(150)][Display(Name = "Hãng / nước sản xuất")] public string? Manufacturer { get; set; }
    [Range(0, 1_000_000_000)][Display(Name = "Đơn giá")] public decimal Price { get; set; }
    [Display(Name = "Thuộc danh mục BHYT")] public bool IsBhyt { get; set; } = true;
    [Range(0, 100)][Display(Name = "Tỷ lệ thanh toán BHYT (%)")] public decimal BhytRatePct { get; set; } = 100;
    [Range(0, 1_000_000)][Display(Name = "Tồn tối thiểu")] public decimal MinStock { get; set; }
    [Display(Name = "Đang sử dụng")] public bool IsActive { get; set; } = true;
    /// <summary>Vật tư y tế: dùng chung kho theo lô với thuốc nhưng không kê đơn</summary>
    [Display(Name = "Là vật tư y tế")] public bool IsSupply { get; set; }
    /// <summary>Thuốc kiểm soát đặc biệt (gây nghiện, hướng thần, tiền chất): theo dõi sổ riêng</summary>
    [Display(Name = "Thuốc kiểm soát đặc biệt")] public bool IsControlled { get; set; }
    /// <summary>Kháng sinh: 0 không theo dõi, 1 phải được duyệt trước khi cấp phát, 2 theo dõi sử dụng</summary>
    [Range(0, 2)][Display(Name = "Quản lý kháng sinh")] public int AntibioticTier { get; set; }
}

public class DrugInteraction
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string IngredientA { get; set; } = string.Empty;
    [Required, StringLength(100)] public string IngredientB { get; set; } = string.Empty;
    public InteractionSeverity Severity { get; set; } = InteractionSeverity.Moderate;
    [StringLength(500)] public string Description { get; set; } = string.Empty;
}

public class Supplier
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(200)] public string Name { get; set; } = string.Empty;
    [StringLength(20)] public string? TaxCode { get; set; }
    [StringLength(300)] public string? Address { get; set; }
    [StringLength(30)] public string? Phone { get; set; }
}

public class Warehouse
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    public WarehouseType Type { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Tồn kho theo lô – hạn dùng</summary>
public class DrugLot
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    [Required, StringLength(50)] public string LotNo { get; set; } = string.Empty;
    public DateTime ExpiryDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

/// <summary>Phiếu kho (nhập / xuất / chuyển / cấp phát / kiểm kê / hủy)</summary>
public class StockTransaction
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.Now;
    public StockTxType Type { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    /// <summary>Kho đối ứng khi chuyển kho</summary>
    public int? CounterWarehouseId { get; set; }
    public Warehouse? CounterWarehouse { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    [StringLength(50)] public string? InvoiceNo { get; set; }
    public int? PrescriptionId { get; set; }
    public Prescription? Prescription { get; set; }
    /// <summary>Hồ sơ được xuất vật tư</summary>
    public int? EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    /// <summary>Phiếu gốc khi khoa hoàn trả</summary>
    public int? SourceTransactionId { get; set; }
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public List<StockTransactionLine> Lines { get; set; } = new();
    /// <summary>+1 tăng tồn, -1 giảm tồn</summary>
    [NotMapped] public int Sign => Type is StockTxType.Receipt or StockTxType.TransferIn or StockTxType.ConsumeReturn or StockTxType.DepartmentReturn ? 1 : Type == StockTxType.Adjust ? 0 : -1;
}

public class StockTransactionLine
{
    public int Id { get; set; }
    public int StockTransactionId { get; set; }
    public StockTransaction? StockTransaction { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    public int? DrugLotId { get; set; }
    public DrugLot? DrugLot { get; set; }
    [Required, StringLength(50)] public string LotNo { get; set; } = string.Empty;
    public DateTime ExpiryDate { get; set; }
    /// <summary>Số lượng có dấu: dương = tăng tồn, âm = giảm tồn</summary>
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    /// <summary>Dòng hợp đồng thầu được trừ số lượng khi nhập kho</summary>
    public int? TenderItemId { get; set; }
    public TenderItem? TenderItem { get; set; }
}

// =====================================================================
//  BỆNH NHÂN & ĐỢT KHÁM / ĐIỀU TRỊ
// =====================================================================
public class Patient
{
    public int Id { get; set; }
    [StringLength(20)][Display(Name = "Mã bệnh nhân")] public string Code { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập họ tên"), StringLength(150)][Display(Name = "Họ và tên")] public string FullName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Nhập ngày sinh")][Display(Name = "Ngày sinh")] public DateTime DateOfBirth { get; set; }
    [Display(Name = "Giới tính")] public Gender Gender { get; set; } = Gender.Male;
    [StringLength(20)][Display(Name = "Số CCCD / định danh")] public string? IdentityNo { get; set; }
    [StringLength(20)][Display(Name = "Điện thoại")] public string? Phone { get; set; }
    [StringLength(300)][Display(Name = "Địa chỉ")] public string? Address { get; set; }
    [StringLength(50)][Display(Name = "Dân tộc")] public string Ethnicity { get; set; } = "Kinh";
    [Required(ErrorMessage = "Nhập mã quốc tịch"), RegularExpression(@"\d{3}", ErrorMessage = "Mã quốc tịch gồm 3 chữ số"), StringLength(3)][Display(Name = "Mã quốc tịch")]
    public string Nationality { get; set; } = "000";
    [StringLength(100)][Display(Name = "Nghề nghiệp")] public string? Occupation { get; set; }
    [StringLength(500)][Display(Name = "Tiền sử dị ứng")] public string? Allergies { get; set; }
    /// <summary>Chỉ ghi ở trang truyền máu sau khi có kết quả định nhóm</summary>
    public BloodGroup? BloodGroup { get; set; }
    [StringLength(150)][Display(Name = "Người thân")] public string? RelativeName { get; set; }
    [StringLength(20)][Display(Name = "ĐT người thân")] public string? RelativePhone { get; set; }
    // Thẻ BHYT gần nhất (điền sẵn khi tiếp đón lần sau)
    [StringLength(15)][Display(Name = "Số thẻ BHYT")] public string? InsuranceCardNo { get; set; }
    [StringLength(10)][Display(Name = "Nơi ĐKKCB ban đầu")] public string? InsuranceFacility { get; set; }
    [Display(Name = "Thẻ có giá trị từ")] public DateTime? InsuranceFrom { get; set; }
    [Display(Name = "Thẻ có giá trị đến")] public DateTime? InsuranceTo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    /// <summary>Hồ sơ trùng đã gộp vào hồ sơ này: không còn dùng</summary>
    public int? MergedIntoId { get; set; }
    public List<Encounter> Encounters { get; set; } = new();
    [NotMapped] public int Age => DateTime.Today.Year - DateOfBirth.Year - (DateTime.Today.DayOfYear < DateOfBirth.DayOfYear ? 1 : 0);
    [NotMapped] public string AgeText => Age >= 6 ? HIS.Web.Infrastructure.Lang.L("{0} tuổi", Age) : HIS.Web.Infrastructure.Lang.L("{0} tháng", (int)((DateTime.Today - DateOfBirth).TotalDays / 30.4));
}

/// <summary>Một lượt khám bệnh / đợt điều trị (MA_LK)</summary>
public class Encounter
{
    public int Id { get; set; }
    /// <summary>Mã liên kết – MA_LK</summary>
    [Required, StringLength(20)] public string Number { get; set; } = string.Empty;
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }
    public EncounterType Type { get; set; } = EncounterType.Outpatient;
    public PatientCategory Category { get; set; } = PatientCategory.Fee;
    public bool IsEmergency { get; set; }
    public EncounterStatus Status { get; set; } = EncounterStatus.Waiting;
    public DateTime ReceivedAt { get; set; } = DateTime.Now;
    public int? ReceivedById { get; set; }
    public AppUser? ReceivedBy { get; set; }

    // ---- BHYT (ảnh chụp thông tin thẻ tại thời điểm tiếp đón)
    [StringLength(15)] public string? CardNo { get; set; }
    [StringLength(10)] public string? CardFacility { get; set; }
    public DateTime? CardFrom { get; set; }
    public DateTime? CardTo { get; set; }
    /// <summary>Mức hưởng theo thẻ (%)</summary>
    public decimal BenefitPct { get; set; }
    /// <summary>Đúng tuyến: KCB ban đầu đúng nơi đăng ký / có giấy chuyển / cấp cứu</summary>
    public bool IsRightRoute { get; set; } = true;
    [StringLength(10)] public string? ReferralFrom { get; set; }

    // ---- Khám
    public int? ExamRoomId { get; set; }
    public Room? ExamRoom { get; set; }
    public int QueueNo { get; set; }
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    /// <summary>Khoa đang điều trị (nội trú) hoặc khoa khám bệnh</summary>
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [StringLength(500)] public string? Reason { get; set; }
    [StringLength(2000)] public string? History { get; set; }
    [StringLength(2000)] public string? Examination { get; set; }
    public DateTime? ExamStartedAt { get; set; }

    // ---- Chẩn đoán & kết thúc
    public int? MainIcdId { get; set; }
    public Icd10? MainIcd { get; set; }
    /// <summary>Mã bệnh kèm theo, phân cách bằng dấu ;</summary>
    [StringLength(200)] public string? SecondaryIcds { get; set; }
    [StringLength(500)] public string? DiagnosisText { get; set; }
    [StringLength(2000)] public string? Conclusion { get; set; }
    [StringLength(1000)] public string? Advice { get; set; }
    public TreatmentResult? Result { get; set; }
    public DischargeType? DischargeType { get; set; }
    [StringLength(200)] public string? TransferTo { get; set; }
    public DateTime? EndedAt { get; set; }

    // ---- Nội trú
    public DateTime? AdmittedAt { get; set; }
    [StringLength(2000)] public string? TreatmentMethod { get; set; }
    [StringLength(1000)] public string? DischargeCondition { get; set; }

    // ---- Thanh toán
    public DateTime? SettledAt { get; set; }
    public int? SettledById { get; set; }
    public AppUser? SettledBy { get; set; }
    public decimal TotalCost { get; set; }
    public decimal BhytCost { get; set; }
    public decimal InsurancePays { get; set; }
    public decimal PatientCoPay { get; set; }
    public decimal PatientSelfPay { get; set; }
    /// <summary>Mức hưởng thực tế khi quyết toán (sau khi áp tuyến / chi phí thấp)</summary>
    public decimal AppliedBenefitPct { get; set; }
    public int? BhytBatchId { get; set; }
    public BhytBatch? BhytBatch { get; set; }

    public List<VitalSign> Vitals { get; set; } = new();
    public List<ServiceOrder> ServiceOrders { get; set; } = new();
    public List<Prescription> Prescriptions { get; set; } = new();
    public List<Charge> Charges { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public List<BedAssignment> BedAssignments { get; set; } = new();
    public List<TreatmentNote> TreatmentNotes { get; set; } = new();

    [NotMapped] public decimal PatientPays => PatientCoPay + PatientSelfPay;
    [NotMapped] public bool IsLocked => Status is EncounterStatus.Settled or EncounterStatus.Cancelled;
    [NotMapped] public bool IsBhyt => Category == PatientCategory.Bhyt;
    /// <summary>Số ngày điều trị – SO_NGAY_DTRI</summary>
    [NotMapped] public int TreatmentDays => Type == EncounterType.Inpatient && AdmittedAt.HasValue
        ? Math.Max(1, ((EndedAt ?? DateTime.Now).Date - AdmittedAt.Value.Date).Days + 1) : 0;
}

public class VitalSign
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public DateTime MeasuredAt { get; set; } = DateTime.Now;
    [Display(Name = "Mạch (lần/phút)")] public int? Pulse { get; set; }
    [Display(Name = "Nhiệt độ (°C)")] public decimal? Temperature { get; set; }
    [Display(Name = "HA tâm thu")] public int? Systolic { get; set; }
    [Display(Name = "HA tâm trương")] public int? Diastolic { get; set; }
    [Display(Name = "Nhịp thở (lần/phút)")] public int? RespiratoryRate { get; set; }
    [Display(Name = "SpO2 (%)")] public int? SpO2 { get; set; }
    [Display(Name = "Cân nặng (kg)")] public decimal? Weight { get; set; }
    [Display(Name = "Chiều cao (cm)")] public decimal? Height { get; set; }
    [Display(Name = "Đang thở oxy")] public bool OnOxygen { get; set; }
    [Display(Name = "Giảm ý thức / lú lẫn mới")] public bool ReducedConsciousness { get; set; }
    public int? MeasuredById { get; set; }
    public AppUser? MeasuredBy { get; set; }
    [NotMapped] public string BloodPressure => Systolic.HasValue ? $"{Systolic}/{Diastolic}" : "";
    [NotMapped] public decimal? Bmi => Weight.HasValue && Height > 0 ? Math.Round(Weight.Value / (Height.Value / 100 * Height.Value / 100), 1) : null;
}

// =====================================================================
//  CHỈ ĐỊNH CẬN LÂM SÀNG / DỊCH VỤ
// =====================================================================
public class ServiceOrder
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public DateTime OrderedAt { get; set; } = DateTime.Now;
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public List<ServiceOrderItem> Items { get; set; } = new();
}

public class ServiceOrderItem
{
    public int Id { get; set; }
    public int ServiceOrderId { get; set; }
    public ServiceOrder? ServiceOrder { get; set; }
    public int ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    public decimal Quantity { get; set; } = 1;
    public OrderItemStatus Status { get; set; } = OrderItemStatus.Ordered;
    public DateTime? StartedAt { get; set; }
    public int? PerformedById { get; set; }
    public AppUser? PerformedBy { get; set; }
    public DateTime? ResultAt { get; set; }
    /// <summary>Mô tả kết quả (CĐHA, TDCN, thủ thuật)</summary>
    [StringLength(4000)] public string? ResultText { get; set; }
    [StringLength(1000)] public string? Conclusion { get; set; }
    public int? ApprovedById { get; set; }
    public AppUser? ApprovedBy { get; set; }
    [StringLength(300)] public string? Note { get; set; }
    /// <summary>Đường dẫn xem ảnh trên PACS</summary>
    [StringLength(500)] public string? StudyUrl { get; set; }
    public List<LabResult> Results { get; set; } = new();
}

public class LabResult
{
    public int Id { get; set; }
    public int ServiceOrderItemId { get; set; }
    public ServiceOrderItem? ServiceOrderItem { get; set; }
    public int LabParameterId { get; set; }
    public LabParameter? LabParameter { get; set; }
    [StringLength(100)] public string Value { get; set; } = string.Empty;
    /// <summary>H = cao, L = thấp, A = bất thường</summary>
    [StringLength(2)] public string? Flag { get; set; }
}

// =====================================================================
//  ĐƠN THUỐC / Y LỆNH THUỐC
// =====================================================================
public class Prescription
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public PrescriptionType Type { get; set; }
    public DateTime PrescribedAt { get; set; } = DateTime.Now;
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    /// <summary>Số ngày dùng thuốc (đơn ngoại trú)</summary>
    public int Days { get; set; } = 1;
    public PrescriptionStatus Status { get; set; } = PrescriptionStatus.Pending;
    public DateTime? DispensedAt { get; set; }
    public int? DispensedById { get; set; }
    public AppUser? DispensedBy { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public List<PrescriptionItem> Items { get; set; } = new();
}

public class PrescriptionItem
{
    public int Id { get; set; }
    public int PrescriptionId { get; set; }
    public Prescription? Prescription { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Cách dùng, VD: "Sáng 1 viên, tối 1 viên, uống sau ăn"</summary>
    [StringLength(300)] public string Dosage { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
}

// =====================================================================
//  NỘI TRÚ
// =====================================================================
public class BedAssignment
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public int BedId { get; set; }
    public Bed? Bed { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public DateTime FromAt { get; set; } = DateTime.Now;
    public DateTime? ToAt { get; set; }
}

/// <summary>Phiếu điều trị: diễn biến bệnh – y lệnh (XML5)</summary>
public class TreatmentNote
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public DateTime NoteAt { get; set; } = DateTime.Now;
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    [Required, StringLength(4000)] public string Progress { get; set; } = string.Empty;
    [StringLength(4000)] public string? Orders { get; set; }
    [StringLength(2000)] public string? Care { get; set; }
}

public class DepartmentTransfer
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public int FromDepartmentId { get; set; }
    public Department? FromDepartment { get; set; }
    public int ToDepartmentId { get; set; }
    public Department? ToDepartment { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public int? ById { get; set; }
    public AppUser? By { get; set; }
    [StringLength(300)] public string? Reason { get; set; }
}

// =====================================================================
//  VIỆN PHÍ
// =====================================================================
/// <summary>Một dòng chi phí trong bảng kê (mẫu 01/BV)</summary>
public class Charge
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public ChargeSource Source { get; set; }
    public int? ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    public int? DrugId { get; set; }
    public Drug? Drug { get; set; }
    public int? ServiceOrderItemId { get; set; }
    public int? PrescriptionItemId { get; set; }
    public int? BedId { get; set; }
    public int? StockTransactionId { get; set; }
    [Required, StringLength(300)] public string Name { get; set; } = string.Empty;
    [StringLength(30)] public string Unit { get; set; } = "Lần";
    /// <summary>MA_NHOM</summary>
    public int XmlGroup { get; set; }
    public decimal Quantity { get; set; } = 1;
    /// <summary>Đơn giá bệnh viện áp dụng cho người bệnh</summary>
    public decimal UnitPrice { get; set; }
    /// <summary>Đơn giá BHYT</summary>
    public decimal BhytUnitPrice { get; set; }
    public bool IsBhytCovered { get; set; }
    /// <summary>TYLE_TT_BH</summary>
    public decimal BhytRatePct { get; set; } = 100;
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? DoctorId { get; set; }
    public AppUser? Doctor { get; set; }
    public DateTime OrderedAt { get; set; } = DateTime.Now;
    public bool IsCancelled { get; set; }
    /// <summary>Phiếu thu trước (người bệnh thu phí đóng trước khi làm CLS)</summary>
    public int? PrepaymentId { get; set; }
    public Payment? Prepayment { get; set; }
    // ---- Kết quả quyết toán
    public decimal Amount { get; set; }
    public decimal BhytAmount { get; set; }
    public decimal InsurancePays { get; set; }
    public decimal PatientCoPay { get; set; }
    public decimal PatientSelfPay { get; set; }
    [NotMapped] public decimal PatientPays => PatientCoPay + PatientSelfPay;
}

/// <summary>Phiếu thu / hoàn tiền</summary>
public class Payment
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public PaymentKind Kind { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    /// <summary>Luôn dương; chiều tiền xác định theo Kind (Refund là chi ra)</summary>
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.Now;
    public int? CashierId { get; set; }
    public AppUser? Cashier { get; set; }
    [StringLength(300)] public string? Note { get; set; }
    public bool IsCancelled { get; set; }
    [StringLength(300)] public string? CancelReason { get; set; }
    /// <summary>Số hóa đơn điện tử đã xuất trên phần mềm hóa đơn</summary>
    [StringLength(50)] public string? InvoiceNo { get; set; }
    /// <summary>Đã đối chiếu tiền về tài khoản (chuyển khoản, thẻ)</summary>
    public DateTime? ConfirmedAt { get; set; }
    public int? ConfirmedById { get; set; }
    [NotMapped] public decimal SignedAmount => IsCancelled ? 0 : Kind == PaymentKind.Refund ? -Amount : Amount;
}

/// <summary>Lô dữ liệu XML gửi cổng giám định BHYT</summary>
public class BhytBatch
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public int RecordCount { get; set; }
    public decimal TotalCost { get; set; }
    public decimal TotalInsurance { get; set; }
    [Required, StringLength(100)] public string FileName { get; set; } = string.Empty;
    /// <summary>Nội dung file XML (GIAMDINHHS)</summary>
    [Column(TypeName = "text")] public string Xml { get; set; } = string.Empty;
}

/// <summary>Nhật ký truy cập & thao tác (yêu cầu bảo mật hồ sơ bệnh án)</summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public int? UserId { get; set; }
    [StringLength(50)] public string? Username { get; set; }
    [Required, StringLength(50)] public string Action { get; set; } = string.Empty;
    [StringLength(50)] public string? Entity { get; set; }
    public int? EntityId { get; set; }
    public int? PatientId { get; set; }
    [StringLength(1000)] public string? Detail { get; set; }
    [StringLength(50)] public string? Ip { get; set; }
}
