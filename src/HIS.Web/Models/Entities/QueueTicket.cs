using System.ComponentModel.DataAnnotations;

namespace HIS.Web.Models.Entities;

/// <summary>Số thứ tự quầy tiếp đón do kiosk cấp; đánh lại từ 1 mỗi ngày</summary>
public class QueueTicket
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int Number { get; set; }
    /// <summary>Người cao tuổi, trẻ em, phụ nữ có thai, người khuyết tật…</summary>
    public bool Priority { get; set; }
    public int? AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CalledAt { get; set; }
    public int? CalledById { get; set; }
    public AppUser? CalledBy { get; set; }
    [StringLength(30)] public string? Counter { get; set; }
}
