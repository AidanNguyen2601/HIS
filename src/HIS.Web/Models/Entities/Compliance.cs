using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HIS.Web.Models.Entities;

/// <summary>
/// Ký xác nhận điện tử bệnh án (xác thực lại bằng mật khẩu) – KHÔNG phải chữ ký số có chứng thư CA.
/// Còn hiệu lực (RevokedAt == null) thì nội dung chuyên môn của hồ sơ bị khóa.
/// </summary>
public class EncounterSignature
{
    // ---- Chữ ký số trên mã kiểm tra (khi đã cấu hình chứng thư)
    public string? DigitalSignature { get; set; }
    public string? CertificateData { get; set; }
    [StringLength(300)] public string? CertificateSubject { get; set; }
    public int Id { get; set; }
    public int EncounterId { get; set; }
    public Encounter? Encounter { get; set; }
    public DateTime SignedAt { get; set; } = DateTime.Now;
    public int SignedById { get; set; }
    public AppUser? SignedBy { get; set; }
    [Required, StringLength(200)] public string SignerName { get; set; } = string.Empty;
    /// <summary>SHA-256 của Snapshot</summary>
    [Required, StringLength(64)] public string ContentHash { get; set; } = string.Empty;
    /// <summary>Nội dung chuyên môn tại thời điểm ký (JSON)</summary>
    [Column(TypeName = "text")] public string Snapshot { get; set; } = string.Empty;
    public DateTime? RevokedAt { get; set; }
    public int? RevokedById { get; set; }
    public AppUser? RevokedBy { get; set; }
    [StringLength(300)] public string? RevokeReason { get; set; }
}

/// <summary>Lịch sử sửa / xóa dữ liệu hồ sơ. Không đặt khóa ngoại để lịch sử độc lập với bản ghi gốc.</summary>
public class RecordChange
{
    public long Id { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public int? UserId { get; set; }
    [StringLength(50)] public string? Username { get; set; }
    [Required, StringLength(50)] public string Entity { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public int? EncounterId { get; set; }
    public int? PatientId { get; set; }
    [Required, StringLength(10)] public string Action { get; set; } = string.Empty;
    /// <summary>JSON: danh sách { Field, Old, New }</summary>
    [Column(TypeName = "text")] public string Changes { get; set; } = string.Empty;
}

/// <summary>Ghi nhận đồng ý / rút đồng ý xử lý dữ liệu cá nhân. Chỉ thêm dòng mới, không sửa dòng cũ.</summary>
public class PatientConsent
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public bool Granted { get; set; }
    /// <summary>Hình thức: phiếu giấy đã ký, xác nhận tại quầy, người đại diện…</summary>
    [Required, StringLength(100)] public string Method { get; set; } = string.Empty;
    [StringLength(300)] public string? Note { get; set; }
    public int? RecordedById { get; set; }
    public AppUser? RecordedBy { get; set; }
}
