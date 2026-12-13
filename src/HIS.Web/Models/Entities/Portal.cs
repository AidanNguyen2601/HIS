using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

/// <summary>Tài khoản cổng người bệnh (mỗi hồ sơ bệnh nhân một tài khoản, do nhân viên tiếp đón cấp)</summary>
public class PortalAccount
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }
    public string? PasswordHash { get; set; }
    /// <summary>Băm của mã kích hoạt; xóa sau khi dùng</summary>
    public string? ActivationHash { get; set; }
    public DateTime? ActivationExpiresAt { get; set; }
    /// <summary>Đổi khi cấp lại mã hoặc khóa: phiên đăng nhập cũ hết hiệu lực</summary>
    [StringLength(40)] public string SecurityStamp { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int FailedCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public int? IssuedById { get; set; }
    public AppUser? IssuedBy { get; set; }
    public DateTime IssuedAt { get; set; } = DateTime.Now;
}
