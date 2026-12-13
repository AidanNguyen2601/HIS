using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

// ---------------------------------------------------------------- Danh mục
public enum CatalogKind
{
    [Display(Name = "Dịch vụ kỹ thuật")] Service = 1,
    [Display(Name = "Thuốc, vật tư")] Drug = 2,
    [Display(Name = "ICD-10")] Icd10 = 3,
    [Display(Name = "ICD-9 CM (phẫu thuật, thủ thuật)")] Icd9 = 4
}

/// <summary>Giá có ngày hiệu lực: chưa tới ngày thì chờ, tới ngày thì ghi vào danh mục</summary>
public class PriceSchedule
{
    public int Id { get; set; }
    public int? ServiceItemId { get; set; }
    public ServiceItem? ServiceItem { get; set; }
    public int? DrugId { get; set; }
    public Drug? Drug { get; set; }
    public DateTime EffectiveFrom { get; set; }
    /// <summary>Dịch vụ: giá BHYT. Thuốc: đơn giá.</summary>
    public decimal BhytPrice { get; set; }
    public decimal FeePrice { get; set; }
    public DateTime? AppliedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
}

/// <summary>Danh mục phẫu thuật, thủ thuật ICD-9 CM</summary>
public class ProcedureCode
{
    public int Id { get; set; }
    [Required, StringLength(10)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(300)] public string Name { get; set; } = string.Empty;
}

// ---------------------------------------------------------------- Bệnh án
/// <summary>Biểu mẫu bệnh án (chăm sóc, hội chẩn, cam đoan…). Nội dung là cặp mã trường – giá trị trong DataJson.</summary>
public class ClinicalForm
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    [Required, StringLength(30)] public string Type { get; set; } = string.Empty;
    public string DataJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool IsCancelled { get; set; }
    [StringLength(300)] public string? CancelReason { get; set; }
}

public enum AdministrationStatus
{
    [Display(Name = "Đã dùng")] Given = 1,
    [Display(Name = "Người bệnh từ chối")] Refused = 2,
    [Display(Name = "Tạm hoãn")] Held = 3
}

/// <summary>Điều dưỡng thực hiện y lệnh thuốc</summary>
public class MedicationAdministration
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public int PrescriptionItemId { get; set; }
    public PrescriptionItem? PrescriptionItem { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public decimal Quantity { get; set; }
    public AdministrationStatus Status { get; set; } = AdministrationStatus.Given;
    [StringLength(300)] public string? Note { get; set; }
    public int? NurseId { get; set; }
    public AppUser? Nurse { get; set; }
}

// ---------------------------------------------------------------- Thu ngân, giám định
/// <summary>Ca thu ngân: tiền mặt đầu ca, chốt ca đối chiếu với phiếu thu / chi của người thu</summary>
public class CashShift
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int CashierId { get; set; }
    public AppUser? Cashier { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.Now;
    public decimal OpeningFloat { get; set; }
    public DateTime? ClosedAt { get; set; }
    /// <summary>Tiền mặt phải có khi chốt = đầu ca + thu tiền mặt − chi tiền mặt</summary>
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal CardTotal { get; set; }
    public decimal TransferTotal { get; set; }
    [StringLength(300)] public string? Note { get; set; }
}

public enum RejectionStatus
{
    [Display(Name = "Chờ xử lý")] Open = 1,
    [Display(Name = "Chấp nhận xuất toán")] Accepted = 2,
    [Display(Name = "Đã giải trình, được thanh toán")] Recovered = 3
}

/// <summary>Khoản bị cơ quan BHXH từ chối / xuất toán sau giám định</summary>
public class BhytRejection
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public decimal Amount { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; } = string.Empty;
    public RejectionStatus Status { get; set; } = RejectionStatus.Open;
    [StringLength(500)] public string? Response { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.Now;
    public int? RecordedById { get; set; }
    public AppUser? RecordedBy { get; set; }
}

// ---------------------------------------------------------------- Dược: dự trù, hoàn trả của khoa
public enum RequisitionStatus
{
    [Display(Name = "Chờ cấp")] Pending = 1,
    [Display(Name = "Đã cấp")] Issued = 2,
    [Display(Name = "Từ chối")] Rejected = 3
}

public class DrugRequisition
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public RequisitionStatus Status { get; set; } = RequisitionStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int? CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime? HandledAt { get; set; }
    public int? HandledById { get; set; }
    public AppUser? HandledBy { get; set; }
    public int? StockTransactionId { get; set; }
    public StockTransaction? StockTransaction { get; set; }
    [StringLength(300)] public string? Note { get; set; }
    public List<DrugRequisitionLine> Lines { get; set; } = new();
}

public class DrugRequisitionLine
{
    public int Id { get; set; }
    public int DrugRequisitionId { get; set; }
    public DrugRequisition? DrugRequisition { get; set; }
    public int DrugId { get; set; }
    public Drug? Drug { get; set; }
    public decimal Quantity { get; set; }
}

// ---------------------------------------------------------------- Lưu trữ bệnh án
public class MedicalArchive
{
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    [Required, StringLength(30)] public string ArchiveNo { get; set; } = string.Empty;
    [Required, StringLength(100)] public string Location { get; set; } = string.Empty;
    public DateTime ArchivedAt { get; set; } = DateTime.Now;
    public int? ArchivedById { get; set; }
    public AppUser? ArchivedBy { get; set; }
    public List<ArchiveLoan> Loans { get; set; } = new();
}

public class ArchiveLoan
{
    public int Id { get; set; }
    public int MedicalArchiveId { get; set; }
    public MedicalArchive? MedicalArchive { get; set; }
    [Required, StringLength(150)] public string Borrower { get; set; } = string.Empty;
    [Required, StringLength(300)] public string Purpose { get; set; } = string.Empty;
    public DateTime BorrowedAt { get; set; } = DateTime.Now;
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
}
