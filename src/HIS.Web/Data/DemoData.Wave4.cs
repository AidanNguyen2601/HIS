using Microsoft.EntityFrameworkCore;
using HIS.Web.Controllers;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Data;

/// <summary>Dữ liệu giả cho đợt 3–4: số chờ, biểu mẫu chuyên khoa, kháng sinh, máu, tiêm chủng, thiết bị</summary>
public partial class DemoData
{
    private const string Wave4Marker = "Nạp dữ liệu mẫu đợt 3-4";

    private async Task Wave4Async()
    {
        await LoadCatalogAsync();
        _patientNo = (await _db.Patients.Where(p => p.Phone!.StartsWith("0900000")).Select(p => p.Phone!).ToListAsync())
            .Select(x => int.Parse(x[7..])).DefaultIfEmpty(0).Max();
        As("admin");
        await S<AuditService>().LogAsync(Wave4Marker);

        await QueueTicketsAsync();
        await SpecialtyFormsAsync();
        await AntibioticsAsync();
        await BloodAsync();
        await VaccinationsAsync();
        await EquipmentAsync();
        As("admin");
    }

    private async Task QueueTicketsAsync()
    {
        As("tiepdon");
        for (var i = 0; i < 4; i++) await KioskController.IssueAsync(_db, i == 2, null, DateTime.Now);
        var first = await _db.QueueTickets.Where(t => t.Date == DateTime.Today && t.CalledAt == null).OrderBy(t => t.Number).FirstAsync();
        first.CalledAt = DateTime.Now; first.CalledById = _users["tiepdon"].Id; first.Counter = "1";
        await _db.SaveChangesAsync();
    }

    private async Task SpecialtyFormsAsync()
    {
        var now = DateTime.Now.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var today = DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var inpatient = await EncounterOfAsync("Huỳnh Văn Tám");
        await FormAsync(inpatient, "dieuduong", "DINHDUONG", ("weight", "52"), ("height", "165"), ("loss", "6"), ("intake", "Giảm"),
            ("risk", "Nguy cơ vừa"), ("diet", "Cơm mềm, tăng đạm"), ("note", "Cân lại sau 3 ngày."));
        await FormAsync(inpatient, "dieuduong", "NKBV", ("onset", today), ("kind", "Viêm phổi bệnh viện"), ("device", "Khí dung"),
            ("organism", "Chờ kết quả cấy đờm."), ("isolation", "true"), ("action", "Cách ly giọt bắn, vệ sinh tay."), ("outcome", "Đang hồi phục"));
        await FormAsync(inpatient, "bsnoitru", "TUVANXA", ("at", now), ("partner", "Bệnh viện tuyến trên (dữ liệu mẫu)"), ("consent", "true"),
            ("summary", "Đợt cấp COPD đáp ứng chậm."), ("advice", "Cân nhắc thở máy không xâm nhập nếu PaCO2 tăng."), ("conclusion", "Theo dõi khí máu mỗi 6 giờ."));

        // Danh mục ICD mẫu chưa có mã khám thai và sâu răng
        foreach (var (code, name, chapter) in new[] { ("Z34", "Giám sát thai nghén bình thường", "Chương XXI"), ("K02.1", "Sâu ngà răng", "Chương XI") })
            if (!await _db.Icds.AnyAsync(i => i.Code == code)) _db.Icds.Add(new Icd10 { Code = code, Name = name, Chapter = chapter });
        await _db.SaveChangesAsync();

        // Người bệnh giả riêng cho sản, nhi, y học cổ truyền, răng hàm mặt
        async Task Visit(string name, int age, Gender gender, string icd, string diagnosis, string type, params (string, string)[] values)
        {
            var patient = await NewPatientAsync(name, age, gender);
            var id = await ReceiveAsync(patient, "PK01", "02.1896", "Khám chuyên khoa", "DN4");
            await ExamineAsync(id, "bsnoi", icd, diagnosis, "Khám chuyên khoa (dữ liệu mẫu).");
            await FormAsync(id, "bsnoi", type, values);
        }
        await Visit("Lý Thị Mai", 27, Gender.Female, "Z34", "Theo dõi thai nghén bình thường", "KHAMTHAI",
            ("at", now), ("weeks", "28"), ("para", "1001"), ("weight", "58"), ("pressure", "110/70"), ("fundus", "26"), ("girth", "86"), ("fhr", "142"),
            ("risk", "Nguy cơ thấp"), ("findings", "Thai phát triển phù hợp tuổi thai."), ("plan", "Tái khám sau 4 tuần."));
        await Visit("Bùi Gia Bảo", 3, Gender.Male, "J06.9", "Nhiễm khuẩn hô hấp trên", "KHAMNHI",
            ("weight", "14"), ("height", "95"), ("head", "49"), ("nutrition", "Bình thường"), ("findings", "Viêm họng, điều trị triệu chứng."));
        await Visit("Vũ Thị Sen", 58, Gender.Female, "M54.5", "Đau lưng vùng thấp", "YHCT",
            ("looking", "Sắc mặt nhợt, lưỡi rêu trắng."), ("asking", "Đau mỏi lưng, sợ lạnh."), ("touching", "Mạch trầm trì."),
            ("pattern", "Thận dương hư, hàn thấp."), ("method", "Ôn thận, khu phong tán hàn"), ("treatment", "Thuốc thang, châm cứu, xoa bóp."));
        await Visit("Đỗ Văn Hàm", 34, Gender.Male, "K02.1", "Sâu ngà răng", "RHM",
            ("chart", "36: sâu mặt nhai. 46: đã trám."), ("gum", "Viêm lợi nhẹ"), ("diagnosis", "Sâu ngà răng 36"), ("procedure", "Trám composite răng 36."));
    }

    private async Task AntibioticsAsync()
    {
        As("admin");
        foreach (var (code, tier) in new[] { ("40.88", AntibioticService.Restricted), ("40.48", AntibioticService.Monitored),
                     ("40.51", AntibioticService.Monitored), ("40.86", AntibioticService.Monitored), ("40.150", AntibioticService.Monitored) })
            if (await _db.Drugs.FirstOrDefaultAsync(d => d.Code == code) is { AntibioticTier: 0 } drug) drug.AntibioticTier = tier;
        await _db.SaveChangesAsync();
        _drugs = await _db.Drugs.AsNoTracking().ToDictionaryAsync(d => d.Code);

        var id = await EncounterOfAsync("Huỳnh Văn Tám");
        if (id == null || !_drugs.TryGetValue("40.88", out var ceftriaxon)) return;
        var enc = await _db.Encounters.AsNoTracking().FirstAsync(e => e.Id == id);
        var warehouse = await _db.Warehouses.AsNoTracking().FirstAsync(w => w.Type == WarehouseType.Inpatient);
        // Chỉ kê khi kho còn đủ, để trình nạp không dừng giữa chừng trên CSDL đã dùng lâu
        if (enc.Status != EncounterStatus.Admitted || await S<PharmacyService>().AvailableAsync(warehouse.Id, ceftriaxon.Id) < 2) return;
        As("bsnoitru");
        await S<ClinicalService>().PrescribeAsync(await Enc(id.Value), new List<PrescriptionLineInput> { new(ceftriaxon.Id, 2, "Tiêm tĩnh mạch 2 g, ngày 1 lần") }, 1,
            "Viêm phổi trên nền COPD, chưa đáp ứng sau 48 giờ (dữ liệu mẫu).", acceptWarnings: true);
    }

    private async Task BloodAsync()
    {
        As("xetnghiem");
        var n = 0;
        async Task<BloodUnit?> Unit(BloodComponent component, BloodGroup group, int ml, int days)
        {
            var code = $"MAU-DEMO-{++n:00}";
            if (await _db.BloodUnits.AnyAsync(u => u.Code == code)) return null;
            As("xetnghiem");
            return await S<BloodService>().ReceiveAsync(code, component, group, ml, DateTime.Today.AddDays(days), "Trung tâm truyền máu (dữ liệu mẫu)");
        }
        var first = await Unit(BloodComponent.RedCells, BloodGroup.OPos, 250, 25);
        await Unit(BloodComponent.RedCells, BloodGroup.APos, 250, 2);
        await Unit(BloodComponent.RedCells, BloodGroup.ONeg, 250, 30);
        await Unit(BloodComponent.Plasma, BloodGroup.ABPos, 200, 180);
        await Unit(BloodComponent.Platelets, BloodGroup.BPos, 50, 4);

        var id = await EncounterOfAsync("Huỳnh Văn Tám");
        if (first == null || id == null) return;
        var enc = await _db.Encounters.AsNoTracking().FirstAsync(e => e.Id == id);
        if (enc.Status != EncounterStatus.Admitted) return;
        As("dieuduong");
        var patient = await _db.Patients.FirstAsync(p => p.Id == enc.PatientId);
        if (patient.BloodGroup == null) await S<BloodService>().SetGroupAsync(patient, BloodGroup.OPos);
        if (patient.BloodGroup != BloodGroup.OPos) return;
        As("dieuduong");
        var issued = await S<BloodService>().IssueAsync(await _db.Encounters.Include(e => e.Patient).FirstAsync(e => e.Id == id), first.Id, "Âm tính", true);
        As("dieuduong");
        await S<BloodService>().StartAsync(await _db.Transfusions.Include(t => t.Encounter).FirstAsync(t => t.Id == issued.Id), _users["bsnoitru"].Id);
        As("dieuduong");
        await S<BloodService>().FinishAsync(await _db.Transfusions.Include(t => t.Encounter).FirstAsync(t => t.Id == issued.Id), null);
    }

    private async Task VaccinationsAsync()
    {
        async Task<Vaccination> Screen(int patientId, string vaccine, int dose, bool eligible, string note)
        {
            As("dieuduong");
            return await S<VaccinationService>().ScreenAsync(patientId, new ScreeningInput(vaccine, dose, "VX-DEMO-01", DateTime.Today.AddDays(200), note, eligible));
        }
        var child = await NewPatientAsync("Phan Ngọc Nhi", 1, Gender.Female);
        var done = await Screen(child.PatientId, "Vắc xin 5 trong 1 (dữ liệu mẫu)", 1, true, "Không sốt, tim phổi bình thường.");
        As("dieuduong");
        await S<VaccinationService>().GiveAsync(await _db.Vaccinations.FirstAsync(v => v.Id == done.Id), "Đùi trái", DateTime.Today.AddDays(10));
        var adult = await NewPatientAsync("Mạc Văn Phòng", 45, Gender.Male);
        await Screen(adult.PatientId, "Vắc xin cúm mùa (dữ liệu mẫu)", 1, true, "Không sốt, không tiền sử phản ứng.");
        var deferred = await NewPatientAsync("Tạ Thị Hoãn", 30, Gender.Female);
        await Screen(deferred.PatientId, "Vắc xin viêm gan B (dữ liệu mẫu)", 2, false, "Đang sốt 38,5 độ: hoãn, hẹn lại khi hết sốt.");
    }

    private async Task EquipmentAsync()
    {
        As("admin");
        foreach (var (code, name, department, months, calibration, due, status) in new[]
                 {
                     ("TB-DEMO-01", "Máy thở (dữ liệu mẫu)", "K02", 6, 12, -3, EquipmentStatus.InUse),
                     ("TB-DEMO-02", "Máy siêu âm (dữ liệu mẫu)", "K48", 6, 12, 12, EquipmentStatus.InUse),
                     ("TB-DEMO-03", "Máy phân tích huyết học (dữ liệu mẫu)", "K46", 3, 12, 60, EquipmentStatus.InUse),
                     ("TB-DEMO-04", "Monitor theo dõi (dữ liệu mẫu)", "K03", 12, 12, 200, EquipmentStatus.InUse),
                     ("TB-DEMO-05", "Bơm tiêm điện (dữ liệu mẫu)", "K03", 12, 0, 90, EquipmentStatus.InUse)
                 })
        {
            if (await _db.Equipments.AnyAsync(e => e.Code == code)) continue;
            _db.Equipments.Add(new Equipment
            {
                Code = code, Name = name, DepartmentId = _departments.GetValueOrDefault(department)?.Id, MaintenanceMonths = months, CalibrationMonths = calibration,
                NextMaintenance = DateTime.Today.AddDays(due), NextCalibration = calibration > 0 ? DateTime.Today.AddDays(due + 90) : null,
                PurchasedAt = DateTime.Today.AddYears(-2), Cost = 150_000_000, Status = status, Serial = "SN-" + code[^2..]
            });
        }
        await _db.SaveChangesAsync();
        As("admin");
        if (await _db.Equipments.FirstOrDefaultAsync(e => e.Code == "TB-DEMO-05") is { Status: EquipmentStatus.InUse } pump)
            await S<EquipmentService>().LogAsync(pump, EquipmentEventKind.Breakdown, DateTime.Today, "Báo lỗi tắc đường truyền liên tục.", 0);
    }
}
