using Microsoft.EntityFrameworkCore;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Data;

/// <summary>Phần bổ sung: cổng người bệnh và các tình huống ít gặp của từng nghiệp vụ. Chạy được trên dữ liệu mẫu đã nạp trước đó.</summary>
public partial class DemoData
{
    /// <summary>Mật khẩu chung của các tài khoản cổng người bệnh mẫu (cổng yêu cầu tối thiểu 8 ký tự)</summary>
    public const string PortalPassword = "Nguoibenh@123";

    private readonly List<string> _portalNotes = new();

    private async Task ExtrasAsync()
    {
        await LoadCatalogAsync();
        _patientNo = (await _db.Patients.Where(p => p.Phone!.StartsWith("0900000")).Select(p => p.Phone!).ToListAsync())
            .Select(x => int.Parse(x[7..])).DefaultIfEmpty(0).Max();
        As("admin");
        await S<AuditService>().LogAsync(ExtrasMarker);

        await SpecialCasesAsync();
        await CorrectionsAsync();
        await LowStockAsync();
        await PortalAsync();
        As("admin");
    }

    private async Task<Patient?> FindPatientAsync(string name)
    {
        _db.ChangeTracker.Clear();
        var upper = name.ToUpper();
        return await _db.Patients.FirstOrDefaultAsync(p => p.FullName == upper);
    }

    private async Task<int?> EncounterOfAsync(string name)
    {
        var p = await FindPatientAsync(name);
        return p == null ? null : (await _db.Encounters.Where(e => e.PatientId == p.Id).OrderByDescending(e => e.Id).FirstOrDefaultAsync())?.Id;
    }

    // ------------------------------------------------------------ Cảnh báo thận, dị ứng, chuyển tuyến, trái tuyến, hủy chỉ định / đơn
    private async Task SpecialCasesAsync()
    {
        // Suy giảm chức năng thận: eGFR và cảnh báo metformin, bác sĩ xác nhận vẫn kê
        var renal = await NewPatientAsync("Đoàn Văn Thận", 69, Gender.Male);
        var id = await ReceiveAsync(renal, "PK01", "02.1896", "Tái khám đái tháo đường, mệt", "HT3");
        await ExamineAsync(id, "bsnoi", "E11.9", "Đái tháo đường type 2, theo dõi bệnh thận", "Phù nhẹ hai chân.", "N18.9");
        await OrderAsync(id, "bsnoi", "23.0051.1494", "23.0075.1494");
        await ResultsAsync(id, abnormal: new() { ["CRE"] = "196", ["URE"] = "11.4", ["GLU"] = "8.9" });
        await PrescribeAsync(id, "bsnoi", true, ("40.400", 30m, "Ngày 1 viên sau ăn tối"));
        await FinishAsync(id, "bsnoi");
        await SettleAsync(id);
        await DispenseAsync(id);

        // Chuyển tuyến chuyên môn
        var transfer = await NewPatientAsync("Hoàng Thị Chuyển", 57, Gender.Female);
        id = await ReceiveAsync(transfer, "PK01", "02.1896", "Đau thắt ngực", "DN4");
        await VitalsAsync(id, pulse: 108, systolic: 150, diastolic: 92);
        await ExamineAsync(id, "bsnoi", "I20.9", "Cơn đau thắt ngực, cần can thiệp chuyên sâu", "Đau sau xương ức khi gắng sức.");
        await OrderAsync(id, "bsnoi", "02.0085.1778");
        await ResultsAsync(id, conclusion: "ST chênh xuống ở V4–V6.");
        As("bsnoi");
        await S<ClinicalService>().FinishExamAsync(await Enc(id), TreatmentResult.Unchanged, DischargeType.Transfer, "Bệnh viện tuyến trên (79024)",
            "Chuyển tuyến để chụp mạch vành.", "Đi ngay bằng xe cấp cứu.");
        await SettleAsync(id, PaymentMethod.Transfer);

        // Không đúng tuyến (ngoại trú hưởng 0%)
        var offRoute = await NewPatientAsync("Triệu Văn Tuyến", 36, Gender.Male, "Dao");
        id = await ReceiveAsync(offRoute, "PK02", "02.1896", "Ho, sổ mũi", "DN4", rightRoute: false);
        await ExamineAsync(id, "bsnoi", "J06.9", "Nhiễm trùng hô hấp trên", "Họng đỏ nhẹ.");
        await PrescribeAsync(id, "bsnoi", false, ("40.1", 10m, "Uống 1 viên khi sốt"));
        await FinishAsync(id, "bsnoi");
        await SettleAsync(id);
        await DispenseAsync(id);

        // Đổi y lệnh: hủy đơn và hủy một chỉ định trước khi thực hiện
        var change = await NewPatientAsync("Phùng Thị Đổi", 42, Gender.Female);
        id = await ReceiveAsync(change, "PK02", "02.1896", "Đau đầu kéo dài", "DN4");
        await ExamineAsync(id, "bsnoi", "R51", "Đau đầu", "Không dấu thần kinh khu trú.");
        await OrderAsync(id, "bsnoi", "22.0120.1370", "18.0001.0001");
        As("bsnoi");
        var item = await _db.OrderItems.FirstAsync(x => x.ServiceOrder!.EncounterId == id && x.ServiceItem!.Code == "18.0001.0001");
        await S<ClinicalService>().CancelOrderItemAsync(item, await Enc(id));
        await PrescribeAsync(id, "bsnoi", false, ("40.60", 10m, "Ngày 2 lần sau ăn"));
        As("bsnoi");
        var rx = await _db.Prescriptions.Include(p => p.Items).FirstAsync(p => p.EncounterId == id);
        await S<ClinicalService>().CancelPrescriptionAsync(rx, await Enc(id));
        await PrescribeAsync(id, "bsnoi", false, ("40.1", 10m, "Uống 1 viên khi đau"));

        // Người có tiền sử dị ứng đang chờ khám: kê amoxicillin sẽ hiện cảnh báo
        if (await FindPatientAsync("Trần Thị Bình") is { } allergic
            && !await _db.Encounters.AnyAsync(e => e.PatientId == allergic.Id))
            await ReceiveAsync((++_patientNo, allergic.Id), "PK01", "02.1896", "Viêm họng – lưu ý dị ứng Amoxicillin", "DN4");
    }

    // ------------------------------------------------------------ Hoàn trả vật tư, hủy ca mổ, sửa bệnh án, hủy ký, rút đồng ý
    private async Task CorrectionsAsync()
    {
        if (await EncounterOfAsync("Huỳnh Văn Tám") is int inpatient && (await _db.Encounters.FindAsync(inpatient))!.Status == EncounterStatus.Admitted)
        {
            As("dieuduong");
            var issued = await S<SupplyService>().UseAsync(await Enc(inpatient), _warehouses["KHO-NT"].Id, new[] { new QtyLineInput(_drugs["VT.002"].Id, 2) });
            As("dieuduong");
            await S<SupplyService>().ReturnAsync(await Enc(inpatient), issued.Id);
        }

        var cancelled = await NewPatientAsync("Lại Văn Hoãn", 48, Gender.Male);
        var id = await ReceiveAsync(cancelled, "PK03", "10.1900", "U bã đậu vùng lưng", "DN4");
        await ExamineAsync(id, "bsngoai", "R10.4", "Khối phần mềm vùng lưng, dự kiến tiểu phẫu", "Khối 2 cm, di động.");
        await OrderAsync(id, "bsngoai", "10.9001.0075");
        As("bsngoai");
        var item = await _db.OrderItems.FirstAsync(x => x.ServiceOrder!.EncounterId == id && x.ServiceItem!.Group == ServiceGroup.Procedure);
        var surgery = await S<SurgeryService>().ScheduleAsync(item.Id, _rooms["PTT01"].Id, DateTime.Today.AddDays(2).AddHours(9), 30, "Gây tê tại chỗ", "Khối phần mềm",
            new[] { new SurgeryMemberInput(_users["bsngoai"].Id, SurgeryRole.Surgeon) });
        As("bsngoai");
        await S<SurgeryService>().CancelAsync(surgery.Id);

        // Ký → hủy chữ ký → sửa chẩn đoán → ký lại: có lịch sử sửa đổi để xem
        if (await EncounterOfAsync("Trần Văn Lâm") is int signed)
        {
            var doctor = As("bsnoitru");
            if (await _db.EncounterSignatures.AnyAsync(s => s.EncounterId == signed && s.RevokedAt == null))
            {
                await S<RecordService>().RevokeAsync(await Enc(signed), doctor, "Bổ sung bệnh kèm theo", true);
                As("bsnoitru");
                var enc = await Enc(signed);
                enc.SecondaryIcds = "I10";
                enc.DiagnosisText = "Viêm phổi / Tăng huyết áp";
                await _db.SaveChangesAsync();
                await SignAsync(signed, "bsnoitru");
            }
        }

        if (await FindPatientAsync("Hồ Thị Yến") is { } withdrawn)
        {
            As("tiepdon");
            await S<RecordService>().RecordConsentAsync(withdrawn.Id, false, "Yêu cầu trực tiếp tại quầy", "Không đồng ý dùng dữ liệu ngoài khám chữa bệnh");
        }
    }

    /// <summary>Một thuốc dưới tồn tối thiểu để màn hình cảnh báo có dữ liệu</summary>
    private async Task LowStockAsync()
    {
        As("duoc");
        var lots = await _db.DrugLots.AsNoTracking().Where(l => l.DrugId == _drugs["40.180"].Id && l.Quantity > 0).OrderByDescending(l => l.ExpiryDate).ToListAsync();
        foreach (var (lot, index) in lots.Select((l, i) => (l, i)))
        {
            var keep = index == 0 ? Math.Min(30, lot.Quantity) : 0;
            if (keep == lot.Quantity) continue;
            As("duoc");
            await S<PharmacyService>().AdjustAsync(lot.Id, keep, "Kiểm kê: thu hồi theo thông báo của nhà sản xuất");
        }
    }

    // ------------------------------------------------------------ CỔNG NGƯỜI BỆNH
    private async Task PortalAsync()
    {
        var active = new List<Patient>();
        foreach (var name in new[] { "Đỗ Văn Hưng", "Lý Thị Hoa", "Nông Văn Tú", "Trần Văn Lâm", "Đoàn Văn Thận" })
        {
            if (await FindPatientAsync(name) is not { } p) continue;
            As("tiepdon");
            var code = await S<PortalService>().IssueCodeAsync(p.Id);
            Anonymous();
            var account = await S<PortalService>().ActivateAsync(p.Code, p.DateOfBirth, code, PortalPassword)
                          ?? throw new BusinessException($"Không kích hoạt được tài khoản cổng của {p.Code}.");
            active.Add(p);
            _portalNotes.Add($"{account.Patient!.Code} {p.FullName}: đăng nhập bằng mật khẩu mẫu");
        }

        // Người bệnh tự đặt lịch trên cổng
        var day = 2;
        foreach (var p in active.Take(3))
        {
            Anonymous();
            await S<AppointmentService>().BookAsync(p.Id, null, null, _rooms["PK01"].Id, DateTime.Today.AddDays(day).AddHours(9 + day), "Đặt trên cổng người bệnh: tái khám");
            day++;
        }

        // Một tài khoản bị khóa, một người mới được cấp mã nhưng chưa kích hoạt
        if (active.Count > 2)
        {
            var locked = active[2];
            As("admin");
            await S<PortalService>().SetActiveAsync(locked.Id, false);
            _portalNotes.RemoveAll(n => n.StartsWith(locked.Code));
            _portalNotes.Add($"{locked.Code} {locked.FullName}: đang bị khóa cổng");
        }
        if (await FindPatientAsync("Thạch Thị Sa Ly") is { } pending)
        {
            As("tiepdon");
            var code = await S<PortalService>().IssueCodeAsync(pending.Id);
            _portalNotes.Add($"{pending.Code} {pending.FullName}: chưa kích hoạt, mã {code}, ngày sinh {pending.DateOfBirth:dd/MM/yyyy}");
        }
    }

    private void Anonymous()
    {
        _db.ChangeTracker.Clear();
        S<IHttpContextAccessor>().HttpContext = new DefaultHttpContext();
    }
}
