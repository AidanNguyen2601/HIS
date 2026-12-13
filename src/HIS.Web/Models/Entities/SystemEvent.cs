using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

/// <summary>Sự kiện hệ thống cần người quản trị biết (sao lưu lỗi, khóa tài khoản…). Không chứa dữ liệu người bệnh.</summary>
public class SystemEvent
{
    /// <summary>Do tiến trình sao lưu ghi khi thành công; không gửi đi, chỉ để biết lần sao lưu gần nhất</summary>
    public const string BackupOk = "backup-ok";

    public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    [Required, StringLength(40)] public string Kind { get; set; } = string.Empty;
    [Required, StringLength(100)] public string Key { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Message { get; set; } = string.Empty;
    public DateTime? NotifiedAt { get; set; }
    public int Attempts { get; set; }
    [StringLength(300)] public string? Error { get; set; }
}
