using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

/// <summary>Cài đặt giao diện của một người dùng (cột lưới, cỡ trang, trang yêu thích), dạng JSON</summary>
public class UserPreference
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    [MaxLength(80)] public string Key { get; set; } = "";
    [MaxLength(4000)] public string Value { get; set; } = "";
}
