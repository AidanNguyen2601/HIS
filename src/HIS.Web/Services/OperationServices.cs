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
public record TimeSlot(DateTime At, int RoomId, string Room, int Left);

/// <summary>Bác sĩ có ca tại một phòng và những ngày còn nhận lịch</summary>
public record DoctorDays(int Id, string Name, List<DateOnly> Dates, string? Photo);

public record SpecialtyChoice(int Id, string Name, decimal Fee);

public class AppointmentService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly HisSettings _cfg;
    public AppointmentService(HisDbContext db, CurrentUser me, IOptions<HisSettings> cfg) { _db = db; _me = me; _cfg = cfg.Value; }

    public async Task<Appointment> BookAsync(int? patientId, string? fullName, string? phone, int roomId, DateTime at, string? reason, int? doctorId = null)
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
        var date = DateOnly.FromDateTime(at);
        var holiday = await _db.DaysOff.Where(o => o.DoctorId == null && o.FromDate <= date && date <= o.ToDate).FirstOrDefaultAsync();
        if (holiday != null) throw new BusinessException(L("Ngày {0} bệnh viện nghỉ, không nhận lịch hẹn.", date.ToString("dd/MM/yyyy")));
        if (doctorId.HasValue)
        {
            var free = (await SlotsAsync(doctorId.Value, day)).FirstOrDefault(s => s.At == at && s.RoomId == roomId)
                ?? throw new BusinessException(L("Bác sĩ không có khung khám vào giờ này."));
            if (free.Left == 0) throw new BusinessException(L("Khung giờ này đã đủ lịch hẹn, chọn giờ khác."));
        }
        var minutes = SlotMinutes;
        var slot = day.AddMinutes((int)at.TimeOfDay.TotalMinutes / minutes * minutes);
        var booked = await _db.Appointments.CountAsync(a => a.RoomId == roomId && a.Status != AppointmentStatus.Cancelled && a.ScheduledAt >= slot && a.ScheduledAt < slot.AddMinutes(minutes));
        if (booked >= _cfg.AppointmentSlotCapacity)
            throw new BusinessException(L("Khung {0:HH:mm}–{1:HH:mm} đã đủ {2} lịch hẹn, chọn giờ khác.", slot, slot.AddMinutes(minutes), _cfg.AppointmentSlotCapacity));
        var a = new Appointment
        {
            Number = await DocNumbers.NextAsync(_db, _db.Appointments.Select(x => x.Number), "LH", DateTime.Now), PatientId = patientId,
            FullName = fullName.Trim().ToUpper(), Phone = phone, RoomId = roomId, DoctorId = doctorId, ScheduledAt = at, Reason = reason, CreatedById = _me.Id, CreatedAt = DateTime.Now
        };
        // Bác sĩ có chuyên khoa: chốt dịch vụ khám để người đặt chọn bảo hiểm và thanh toán
        if (doctorId.HasValue)
        {
            a.ServiceItemId = await _db.DoctorProfiles.Where(p => p.Id == doctorId && p.Specialty!.IsActive && p.Specialty.ServiceItem!.IsActive)
                .Select(p => (int?)p.Specialty!.ServiceItemId).FirstOrDefaultAsync();
            if (a.ServiceItemId != null) a.PayToken = Guid.NewGuid().ToString("N");
        }
        _db.Appointments.Add(a);
        await _db.SaveChangesAsync();
        return a;
    }

    public int SlotMinutes => Math.Max(5, _cfg.AppointmentSlotMinutes);

    /// <summary>Các khung giờ còn ở phía trước của bác sĩ trong một ngày, kèm số chỗ còn lại</summary>
    public async Task<List<TimeSlot>> SlotsAsync(int doctorId, DateTime day)
    {
        day = day.Date;
        var weekday = day.DayOfWeek;
        var shifts = await _db.DoctorSchedules.AsNoTracking().Include(s => s.Room)
            .Where(s => s.DoctorId == doctorId && s.Weekday == weekday && s.Room!.IsActive && s.Doctor!.IsActive)
            .OrderBy(s => s.StartTime).ToListAsync();
        var slots = new List<TimeSlot>();
        if (shifts.Count == 0) return slots;
        var date = DateOnly.FromDateTime(day);
        if (await _db.DaysOff.AnyAsync(o => (o.DoctorId == null || o.DoctorId == doctorId) && o.FromDate <= date && date <= o.ToDate)) return slots;
        var next = day.AddDays(1);
        var taken = await _db.Appointments.AsNoTracking()
            .Where(a => a.Status != AppointmentStatus.Cancelled && a.ScheduledAt >= day && a.ScheduledAt < next)
            .Select(a => new { a.DoctorId, a.RoomId, a.ScheduledAt }).ToListAsync();
        var minutes = SlotMinutes;
        foreach (var s in shifts)
        {
            var close = day + s.EndTime.ToTimeSpan();
            for (var at = day + s.StartTime.ToTimeSpan(); at.AddMinutes(minutes) <= close; at = at.AddMinutes(minutes))
            {
                if (at <= DateTime.Now) continue;
                var here = taken.Where(a => a.ScheduledAt >= at && a.ScheduledAt < at.AddMinutes(minutes)).ToList();
                var used = Math.Max(here.Count(a => a.DoctorId == doctorId), here.Count(a => a.RoomId == s.RoomId));
                slots.Add(new TimeSlot(at, s.RoomId, s.Room!.Name, Math.Max(0, _cfg.AppointmentSlotCapacity - used)));
            }
        }
        return slots;
    }

    /// <summary>Chuyên khoa đang có bác sĩ xếp lịch, kèm giá khám thu phí</summary>
    public async Task<List<SpecialtyChoice>> SpecialtiesAsync() => await _db.Specialties.AsNoTracking()
        .Where(s => s.IsActive && s.ServiceItem!.IsActive && _db.DoctorProfiles.Any(p => p.SpecialtyId == s.Id
            && _db.DoctorSchedules.Any(c => c.DoctorId == p.Id && c.Room!.IsActive && c.Doctor!.IsActive)))
        .OrderBy(s => s.Name).Select(s => new SpecialtyChoice(s.Id, s.Name, s.ServiceItem!.FeePrice)).ToListAsync();

    /// <summary>Bác sĩ có ca tại một phòng hoặc thuộc một chuyên khoa, kèm các ngày trong <paramref name="days"/> ngày tới còn nhận lịch</summary>
    public async Task<List<DoctorDays>> DoctorsAsync(int? roomId, int days, int? specialtyId = null)
    {
        if (roomId == null && specialtyId == null) return new();
        var shifts = await _db.DoctorSchedules.AsNoTracking()
            .Where(s => s.Room!.IsActive && s.Doctor!.IsActive && (roomId == null || s.RoomId == roomId)
                && (specialtyId == null || _db.DoctorProfiles.Any(p => p.Id == s.DoctorId && p.SpecialtyId == specialtyId)))
            .Select(s => new { s.DoctorId, s.Doctor!.Title, s.Doctor.FullName, s.Weekday }).ToListAsync();
        var ids = shifts.Select(s => s.DoctorId).Distinct().ToList();
        var photos = await _db.DoctorProfiles.Where(p => ids.Contains(p.Id) && p.Photo != null)
            .ToDictionaryAsync(p => p.Id, p => p.PhotoVersion);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var off = await _db.DaysOff.AsNoTracking().Where(o => o.ToDate >= today).ToListAsync();
        var window = Enumerable.Range(0, Math.Clamp(days, 1, 90)).Select(today.AddDays).ToList();
        return shifts.GroupBy(s => new { s.DoctorId, s.Title, s.FullName }).OrderBy(g => g.Key.FullName).Select(g =>
        {
            var weekdays = g.Select(s => s.Weekday).ToHashSet();
            var dates = window.Where(d => weekdays.Contains(d.DayOfWeek)
                && !off.Any(o => (o.DoctorId == null || o.DoctorId == g.Key.DoctorId) && o.FromDate <= d && d <= o.ToDate)).ToList();
            var photo = photos.TryGetValue(g.Key.DoctorId, out var version) ? $"/Slots/Photo/{g.Key.DoctorId}?v={version}" : null;
            return new DoctorDays(g.Key.DoctorId, $"{g.Key.Title} {g.Key.FullName}".Trim(), dates, photo);
        }).ToList();
    }

    /// <summary>Khai ngày nghỉ; trả về số lịch đã đặt rơi vào thời gian đó để liên hệ người bệnh</summary>
    public async Task<int> AddDayOffAsync(int? doctorId, DateOnly from, DateOnly to, string? reason)
    {
        if (doctorId.HasValue && !await _db.Users.AnyAsync(u => u.Id == doctorId && u.Role == AppRoles.Doctor)) throw new BusinessException(L("Chọn bác sĩ."));
        if (from < DateOnly.FromDateTime(DateTime.Today) || to < from || to.DayNumber - from.DayNumber > 365)
            throw new BusinessException(L("Ngày nghỉ phải từ hôm nay trở đi, ngày kết thúc không trước ngày bắt đầu."));
        reason = reason?.Trim();
        if (reason?.Length > 200) throw new BusinessException(L("Lý do dài quá 200 ký tự."));
        _db.DaysOff.Add(new DayOff { DoctorId = doctorId, FromDate = from, ToDate = to, Reason = reason });
        await _db.SaveChangesAsync();
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return await _db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Booked && a.ScheduledAt >= start && a.ScheduledAt < end
            && (doctorId == null || a.DoctorId == doctorId));
    }

    public async Task AddScheduleAsync(int doctorId, int roomId, DayOfWeek weekday, TimeOnly start, TimeOnly end)
    {
        if (!await _db.Users.AnyAsync(u => u.Id == doctorId && u.Role == AppRoles.Doctor && u.IsActive)) throw new BusinessException(L("Chọn bác sĩ."));
        if (!await _db.Rooms.AnyAsync(r => r.Id == roomId && r.Type == RoomType.Clinic && r.IsActive)) throw new BusinessException(L("Chọn phòng khám."));
        if (!Enum.IsDefined(weekday)) throw new BusinessException(L("Chọn thứ trong tuần."));
        var minutes = SlotMinutes;
        if (start.ToTimeSpan().TotalMinutes % minutes != 0 || (end - start).TotalMinutes < minutes || end <= start)
            throw new BusinessException(L("Giờ bắt đầu phải tròn khung {0} phút và ca dài ít nhất một khung.", minutes));
        await _db.LockAsync("doctor-schedule");
        if (await _db.DoctorSchedules.AnyAsync(s => s.Weekday == weekday && (s.DoctorId == doctorId || s.RoomId == roomId) && s.StartTime < end && start < s.EndTime))
            throw new BusinessException(L("Bác sĩ hoặc phòng đã có ca trùng giờ."));
        _db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = doctorId, RoomId = roomId, Weekday = weekday, StartTime = start, EndTime = end });
        await _db.SaveChangesAsync();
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
        await OnlinePayments.ApplyAsync(_db, a.Id, enc.Id);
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
