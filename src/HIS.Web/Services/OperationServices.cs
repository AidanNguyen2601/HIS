using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

// =====================================================================
//  LỊCH HẸN & GỌI SỐ
// =====================================================================
public class AppointmentService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly HisSettings _cfg;
    public AppointmentService(HisDbContext db, CurrentUser me, IOptions<HisSettings> cfg) { _db = db; _me = me; _cfg = cfg.Value; }

    public async Task<Appointment> BookAsync(int? patientId, string? fullName, string? phone, int roomId, DateTime at, string? reason)
    {
        if (patientId.HasValue)
        {
            var p = await _db.Patients.FindAsync(patientId.Value) ?? throw new BusinessException(L("Không tìm thấy bệnh nhân."));
            fullName = p.FullName;
            phone = string.IsNullOrWhiteSpace(phone) ? p.Phone : phone;
        }
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone)) throw new BusinessException(L("Nhập họ tên và số điện thoại."));
        if (at <= DateTime.Now) throw new BusinessException(L("Giờ hẹn phải ở tương lai."));
        if (!await _db.Rooms.AnyAsync(r => r.Id == roomId && r.Type == RoomType.Clinic && r.IsActive)) throw new BusinessException(L("Chọn phòng khám."));
        phone = phone.Trim();
        var day = at.Date;
        await _db.LockAsync($"slot:{roomId}");
        if (await _db.Appointments.AnyAsync(a => a.Phone == phone && a.FullName == fullName.Trim().ToUpper() && a.Status == AppointmentStatus.Booked && a.ScheduledAt >= day && a.ScheduledAt < day.AddDays(1)))
            throw new BusinessException(L("Người bệnh đã có lịch hẹn trong ngày này."));
        var minutes = Math.Max(5, _cfg.AppointmentSlotMinutes);
        var slot = day.AddMinutes((int)at.TimeOfDay.TotalMinutes / minutes * minutes);
        var booked = await _db.Appointments.CountAsync(a => a.RoomId == roomId && a.Status != AppointmentStatus.Cancelled && a.ScheduledAt >= slot && a.ScheduledAt < slot.AddMinutes(minutes));
        if (booked >= _cfg.AppointmentSlotCapacity)
            throw new BusinessException(L("Khung {0:HH:mm}–{1:HH:mm} đã đủ {2} lịch hẹn, chọn giờ khác.", slot, slot.AddMinutes(minutes), _cfg.AppointmentSlotCapacity));
        var a = new Appointment
        {
            Number = await DocNumbers.NextAsync(_db, _db.Appointments.Select(x => x.Number), "LH", DateTime.Now), PatientId = patientId,
            FullName = fullName.Trim().ToUpper(), Phone = phone, RoomId = roomId, ScheduledAt = at, Reason = reason, CreatedById = _me.Id, CreatedAt = DateTime.Now
        };
        _db.Appointments.Add(a);
        await _db.SaveChangesAsync();
        return a;
    }

    public async Task CancelAsync(int id, string? reason)
    {
        var a = await _db.Appointments.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy lịch hẹn."));
        if (a.Status != AppointmentStatus.Booked) throw new BusinessException(L("Chỉ hủy được lịch hẹn chưa đến."));
        a.Status = AppointmentStatus.Cancelled; a.CancelReason = reason;
        await _db.SaveChangesAsync();
    }

    /// <summary>Gắn lượt tiếp đón vừa tạo vào lịch hẹn</summary>
    public async Task MarkArrivedAsync(int id, Encounter enc)
    {
        var a = await _db.Appointments.FindAsync(id);
        if (a is not { Status: AppointmentStatus.Booked }) return;
        a.Status = AppointmentStatus.Arrived; a.EncounterId = enc.Id; a.PatientId = enc.PatientId;
        await _db.SaveChangesAsync();
    }
}

// =====================================================================
//  PHẪU THUẬT – THỦ THUẬT
// =====================================================================
public record SurgeryMemberInput(int UserId, SurgeryRole Role);

public class SurgeryService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly ParaclinicalService _paraclinical;
    private readonly AuditService _audit;
    public SurgeryService(HisDbContext db, CurrentUser me, ParaclinicalService paraclinical, AuditService audit)
    { _db = db; _me = me; _paraclinical = paraclinical; _audit = audit; }

    /// <summary>Chỉ định thủ thuật – phẫu thuật chưa thực hiện và chưa có lịch</summary>
    public IQueryable<ServiceOrderItem> Unscheduled() => _db.OrderItems
        .Include(i => i.ServiceItem).Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter).ThenInclude(e => e!.Patient)
        .Where(i => i.ServiceItem!.Group == ServiceGroup.Procedure && i.Status == OrderItemStatus.Ordered
                    && i.ServiceOrder!.Encounter!.Status != EncounterStatus.Cancelled
                    && !_db.Surgeries.Any(s => s.ServiceOrderItemId == i.Id && s.Status != SurgeryStatus.Cancelled));

    public async Task<Surgery> ScheduleAsync(int orderItemId, int roomId, DateTime at, int minutes, string? anesthesia, string? preDiagnosis, IReadOnlyCollection<SurgeryMemberInput> members)
    {
        var item = await Unscheduled().FirstOrDefaultAsync(i => i.Id == orderItemId) ?? throw new BusinessException(L("Chỉ định không còn chờ lên lịch."));
        if (!await _db.Rooms.AnyAsync(r => r.Id == roomId && r.Type == RoomType.Operating && r.IsActive)) throw new BusinessException(L("Chọn phòng mổ / phòng thủ thuật."));
        if (at < DateTime.Today) throw new BusinessException(L("Thời gian mổ không được trước hôm nay."));
        if (minutes is < 5 or > 1440) throw new BusinessException(L("Thời lượng từ 5 đến 1440 phút."));
        var team = members.Where(m => m.UserId > 0).ToList();
        if (team.Count(m => m.Role == SurgeryRole.Surgeon) != 1) throw new BusinessException(L("Chọn đúng một phẫu thuật viên chính."));
        if (team.Select(m => m.UserId).Distinct().Count() != team.Count) throw new BusinessException(L("Một người không thể giữ hai vai trò trong cùng ca."));

        // Trùng phòng hoặc trùng người trong khoảng thời gian giao nhau
        await _db.LockAsync("surgery");
        var end = at.AddMinutes(minutes);
        var near = await _db.Surgeries.Include(s => s.Members).ThenInclude(m => m.User)
            .Where(s => (s.Status == SurgeryStatus.Scheduled || s.Status == SurgeryStatus.InProgress) && s.ScheduledAt > at.AddDays(-1) && s.ScheduledAt < end).ToListAsync();
        foreach (var s in near.Where(s => s.ScheduledAt.AddMinutes(s.DurationMinutes) > at))
        {
            if (s.OperatingRoomId == roomId) throw new BusinessException(L("Phòng đã có ca lúc {0:HH:mm dd/MM}.", s.ScheduledAt));
            var busy = s.Members.FirstOrDefault(m => team.Any(t => t.UserId == m.UserId));
            if (busy != null) throw new BusinessException(L("{0} đã có ca lúc {1:HH:mm dd/MM}.", busy.User!.DisplayName, s.ScheduledAt));
        }

        var surgery = new Surgery
        {
            EncounterId = item.ServiceOrder!.EncounterId, ServiceOrderItemId = item.Id, OperatingRoomId = roomId, ScheduledAt = at, DurationMinutes = minutes,
            AnesthesiaMethod = anesthesia, PreDiagnosis = preDiagnosis, CreatedById = _me.Id,
            Members = team.Select(m => new SurgeryMember { UserId = m.UserId, Role = m.Role }).ToList()
        };
        _db.Surgeries.Add(surgery);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Lên lịch phẫu thuật", "Surgery", surgery.Id, item.ServiceOrder.Encounter!.PatientId, item.ServiceItem!.Name);
        return surgery;
    }

    private async Task<Surgery> LoadAsync(int id) =>
        await _db.Surgeries.Include(s => s.Encounter).Include(s => s.ServiceOrderItem).Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == id) ?? throw new BusinessException(L("Không tìm thấy ca phẫu thuật."));

    public async Task StartAsync(int id)
    {
        var s = await LoadAsync(id);
        if (s.Status != SurgeryStatus.Scheduled) throw new BusinessException(L("Ca không ở trạng thái chờ thực hiện."));
        // Kiểm tra đóng tiền và chuyển chỉ định sang "Đang thực hiện"
        await _paraclinical.StartAsync(s.ServiceOrderItem!, s.Encounter!);
        s.Status = SurgeryStatus.InProgress; s.StartedAt = DateTime.Now;
        await _db.SaveChangesAsync();
    }

    public async Task CompleteAsync(int id, string? postDiagnosis, string? report, string? complications, string? anesthesia)
    {
        var s = await LoadAsync(id);
        if (s.Status != SurgeryStatus.InProgress) throw new BusinessException(L("Bắt đầu ca trước khi hoàn thành."));
        if (string.IsNullOrWhiteSpace(postDiagnosis) || string.IsNullOrWhiteSpace(report)) throw new BusinessException(L("Nhập chẩn đoán sau mổ và tường trình."));
        var now = DateTime.Now;
        s.Status = SurgeryStatus.Completed; s.EndedAt = now; s.PostDiagnosis = postDiagnosis; s.Report = report; s.Complications = complications; s.AnesthesiaMethod = anesthesia;
        var item = s.ServiceOrderItem!;
        item.Status = OrderItemStatus.Completed; item.ResultAt = now; item.ResultText = report; item.ApprovedById = _me.Id;
        item.Conclusion = postDiagnosis;
        item.PerformedById = s.Members.First(m => m.Role == SurgeryRole.Surgeon).UserId;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hoàn thành phẫu thuật", "Surgery", s.Id, s.Encounter!.PatientId, s.Encounter.Number);
    }

    public async Task CancelAsync(int id)
    {
        var s = await LoadAsync(id);
        if (s.Status != SurgeryStatus.Scheduled) throw new BusinessException(L("Chỉ hủy được ca chưa bắt đầu."));
        s.Status = SurgeryStatus.Cancelled;
        await _db.SaveChangesAsync();
    }
}

// =====================================================================
//  VẬT TƯ Y TẾ DÙNG CHO NGƯỜI BỆNH
// =====================================================================
public class SupplyService
{
    private readonly HisDbContext _db;
    private readonly PharmacyService _pharmacy;
    private readonly ChargeService _charges;
    private readonly CurrentUser _me;
    public SupplyService(HisDbContext db, PharmacyService pharmacy, ChargeService charges, CurrentUser me)
    { _db = db; _pharmacy = pharmacy; _charges = charges; _me = me; }

    public async Task<StockTransaction> UseAsync(Encounter enc, int warehouseId, IReadOnlyCollection<QtyLineInput> lines)
    {
        ClinicalService.EnsureActive(enc);
        var wh = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == warehouseId && w.IsActive) ?? throw new BusinessException(L("Chọn kho xuất."));
        var items = lines.Where(l => l.Quantity > 0).GroupBy(l => l.DrugId).Select(g => new QtyLineInput(g.Key, g.Sum(x => x.Quantity))).ToList();
        if (!items.Any()) throw new BusinessException(L("Nhập số lượng vật tư."));
        var ids = items.Select(i => i.DrugId).ToList();
        var supplies = await _db.Drugs.Where(d => ids.Contains(d.Id) && d.IsSupply && d.IsActive).ToDictionaryAsync(d => d.Id);
        if (supplies.Count != ids.Count) throw new BusinessException(L("Danh sách có mục không phải vật tư y tế."));

        var now = DateTime.Now;
        var tx = await _pharmacy.IssueAsync(wh.Id, StockTxType.Consume, items.Select(i => (supplies[i.DrugId], i.Quantity)).ToList(), enc.Id, $"Vật tư cho hồ sơ {enc.Number}");
        foreach (var i in items)
            _charges.AddSupply(enc, supplies[i.DrugId], i.Quantity, enc.DepartmentId, _me.Id, tx.Id, now);
        await _db.SaveChangesAsync();
        return tx;
    }

    /// <summary>Hoàn trả toàn bộ một phiếu xuất vật tư: cộng lại đúng lô và hủy chi phí</summary>
    public async Task ReturnAsync(Encounter enc, int transactionId)
    {
        ChargeService.EnsureEditable(enc);
        var charges = await _db.Charges.Where(c => c.StockTransactionId == transactionId && c.EncounterId == enc.Id && !c.IsCancelled).ToListAsync();
        if (!charges.Any()) throw new BusinessException(L("Phiếu đã hoàn trả hoặc không thuộc hồ sơ này."));
        if (charges.Any(c => c.PrepaymentId != null)) throw new BusinessException(L("Vật tư đã thu tiền trước, hủy phiếu thu trước."));
        await _pharmacy.ReverseIssueAsync(transactionId);
        foreach (var c in charges) c.IsCancelled = true;
        await _db.SaveChangesAsync();
    }
}

/// <summary>Chuỗi VietQR (chuẩn EMVCo / NAPAS) để ứng dụng ngân hàng điền sẵn tài khoản, số tiền, nội dung</summary>
public static class VietQr
{
    public static string Payload(string bankBin, string account, decimal amount, string memo)
    {
        static string F(string id, string value) => id + value.Length.ToString("00") + value;
        var beneficiary = F("00", bankBin) + F("01", account);
        var s = F("00", "01") + F("01", "12") + F("38", F("00", "A000000727") + F("01", beneficiary) + F("02", "QRIBFTTA"))
                + F("53", "704") + F("54", Math.Round(amount, 0).ToString("0", System.Globalization.CultureInfo.InvariantCulture))
                + F("58", "VN") + F("62", F("08", memo)) + "6304";
        return s + Crc16(s).ToString("X4");
    }

    /// <summary>CRC-16/CCITT-FALSE</summary>
    public static ushort Crc16(string s)
    {
        ushort crc = 0xFFFF;
        foreach (var b in System.Text.Encoding.ASCII.GetBytes(s))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++) crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
        }
        return crc;
    }
}
