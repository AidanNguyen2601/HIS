using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using HIS.Web.ViewModels;

namespace HIS.Web.Controllers;

[Authorize(Roles = AppRoles.Reception)]
public class ReceptionController : Controller
{
    private readonly HisDbContext _db;
    private readonly ReceptionService _reception;
    private readonly AppointmentService _appointments;
    public ReceptionController(HisDbContext db, ReceptionService reception, AppointmentService appointments) { _db = db; _reception = reception; _appointments = appointments; }

    public async Task<IActionResult> Index(DateTime? date, string? q, EncounterStatus? status)
    {
        var d = (date ?? DateTime.Today).Date;
        var query = _db.Encounters.Include(e => e.Patient).Include(e => e.ExamRoom).Include(e => e.Doctor)
            .Where(e => e.ReceivedAt >= d && e.ReceivedAt < d.AddDays(1));
        if (status.HasValue) query = query.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = Search.Pattern(q);
            query = query.Where(e => EF.Functions.ILike(e.Patient!.FullName, pattern) || e.Number == q.Trim() || e.Patient.Code == q.Trim().ToUpper());
        }
        ViewBag.Date = d; ViewBag.Q = q; ViewBag.Status = status;
        return View(await query.OrderByDescending(e => e.ReceivedAt).ToListAsync());
    }

    private async Task LoadListsAsync()
    {
        var waiting = (await _db.Encounters.Where(e => e.Status == EncounterStatus.Waiting || e.Status == EncounterStatus.InExam)
            .Select(e => e.ExamRoomId).ToListAsync()).GroupBy(x => x).ToDictionary(g => g.Key ?? 0, g => g.Count());
        ViewBag.Rooms = (await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync())
            .Select(r => new SelectListItem(L("{0} – đang chờ {1}", r.Name, waiting.GetValueOrDefault(r.Id)), r.Id.ToString())).ToList();
        ViewBag.ExamServices = (await _db.Services.Where(s => s.Group == ServiceGroup.Exam && s.IsActive).OrderBy(s => s.Name).ToListAsync())
            .Select(s => new SelectListItem(L("{0} – BHYT {1} / thu phí {2}", s.Name, s.BhytPrice.ToMoney(), s.FeePrice.ToMoney()), s.Id.ToString())).ToList();
    }

    /// <summary>Đầu đọc mã QR trên CCCD gắn chip gõ chuỗi vào ô rồi Enter. Dùng POST để số định danh không nằm trên địa chỉ.</summary>
    [HttpPost]
    public async Task<IActionResult> ScanCccd(string? qr)
    {
        var card = CccdQr.Parse(qr) ?? throw new BusinessException(L("Không đọc được mã QR trên CCCD."));
        var existing = await _db.Patients.Where(p => p.IdentityNo == card.IdentityNo && p.MergedIntoId == null).Select(p => (int?)p.Id).FirstOrDefaultAsync();
        if (existing != null) return RedirectToAction(nameof(Create), new { patientId = existing });
        TempData["Cccd"] = qr;
        return RedirectToAction(nameof(Create));
    }

    /// <summary>Tiếp đón: tìm bệnh nhân cũ (q) hoặc nhập mới; patientId = dùng hồ sơ cũ</summary>
    public async Task<IActionResult> Create(string? q, int? patientId, int? appointmentId)
    {
        var vm = new ReceptionViewModel();
        var appointment = appointmentId.HasValue ? await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.Status == AppointmentStatus.Booked) : null;
        if (appointment != null) patientId ??= appointment.PatientId;
        if (patientId == null && TempData["Cccd"] is string qr && CccdQr.Parse(qr) is { } card)
            vm.Patient = new Patient { IdentityNo = card.IdentityNo, FullName = card.FullName, DateOfBirth = card.DateOfBirth, Gender = card.Gender, Address = card.Address };
        if (patientId.HasValue)
        {
            var p = await _db.Patients.FindAsync(patientId.Value);
            if (p == null) return NotFound();
            vm.Patient = p;
            vm.CardNo = p.InsuranceCardNo; vm.CardFacility = p.InsuranceFacility; vm.CardFrom = p.InsuranceFrom; vm.CardTo = p.InsuranceTo;
            vm.Category = !string.IsNullOrEmpty(p.InsuranceCardNo) && p.InsuranceTo >= DateTime.Today ? PatientCategory.Bhyt : PatientCategory.Fee;
        }
        if (appointment != null)
        {
            vm.AppointmentId = appointment.Id; vm.ExamRoomId = appointment.RoomId; vm.Reason = appointment.Reason;
            // Điền theo lựa chọn người bệnh đã khai khi đặt lịch
            if (appointment.Coverage == Coverage.Bhyt) { vm.Category = PatientCategory.Bhyt; vm.CardNo = appointment.InsuranceCardNo; }
            else if (appointment.Coverage == Coverage.Private) vm.Category = PatientCategory.Fee;
            if (!patientId.HasValue) { vm.Patient.FullName = appointment.FullName; vm.Patient.Phone = appointment.Phone; vm.Category = PatientCategory.Fee; q ??= appointment.Phone; }
        }
        if (!string.IsNullOrWhiteSpace(q))
            ViewBag.Matches = await PatientsController.Filter(_db, q).OrderByDescending(p => p.Id).Take(20).ToListAsync();
        ViewBag.Q = q;
        await LoadListsAsync();
        if (appointment?.ServiceItemId is int exam) vm.ExamServiceId = exam;
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ReceptionViewModel vm)
    {
        ModelState.Remove("Patient.Code");
        if (!ModelState.IsValid) { await LoadListsAsync(); return View(vm); }
        try
        {
            var p = await _reception.SavePatientAsync(vm.Patient);
            var enc = await _reception.ReceiveAsync(p, new ReceptionInput(vm.Category, vm.CardNo, vm.CardFacility, vm.CardFrom, vm.CardTo,
                vm.IsRightRoute, vm.ReferralFrom, vm.IsEmergency, vm.ExamRoomId, vm.ExamServiceId, vm.Reason));
            if (vm.AppointmentId.HasValue) await _appointments.MarkArrivedAsync(vm.AppointmentId.Value, enc);
            TempData["Success"] = L("Đã tiếp đón {0} – mã hồ sơ {1}, số thứ tự {2}.", p.FullName, enc.Number, enc.QueueNo);
            return RedirectToAction(nameof(Ticket), new { id = enc.Id });
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadListsAsync();
            return View(vm);
        }
    }

    /// <summary>Phiếu số thứ tự khám</summary>
    public async Task<IActionResult> Ticket(int id)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).Include(e => e.ExamRoom).Include(e => e.Charges).FirstOrDefaultAsync(e => e.Id == id);
        return enc == null ? NotFound() : View(enc);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var enc = await _db.Encounters.FindAsync(id);
        if (enc == null) return NotFound();
        await _reception.CancelAsync(enc, reason ?? "");
        TempData["Success"] = L("Đã hủy lượt tiếp đón {0}.", enc.Number);
        return RedirectToAction(nameof(Index));
    }
}
