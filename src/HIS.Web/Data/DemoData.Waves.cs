using Microsoft.EntityFrameworkCore;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Data;

/// <summary>Dữ liệu mẫu cho các chức năng đợt 1–2. Chạy được trên dữ liệu mẫu đã nạp trước đó.</summary>
public partial class DemoData
{
    private const string WavesMarker = "Nạp dữ liệu mẫu đợt 1-2";

    private async Task WavesAsync()
    {
        await LoadCatalogAsync();
        _patientNo = (await _db.Patients.Where(p => p.Phone!.StartsWith("0900000")).Select(p => p.Phone!).ToListAsync())
            .Select(x => int.Parse(x[7..])).DefaultIfEmpty(0).Max();
        As("admin");
        await S<AuditService>().LogAsync(WavesMarker);

        await CatalogExtrasAsync();
        await RequisitionsAsync();
        await ClinicalFormsAsync();
        await AdministrationsAsync();
        await CashShiftsAsync();
        await RejectionsAsync();
        await ArchivesAsync();
        await DuplicatesAsync();
        As("admin");
    }

    /// <summary>Mã ICD-9 CM, một giá chờ ngày hiệu lực và hai thuốc kiểm soát đặc biệt</summary>
    private async Task CatalogExtrasAsync()
    {
        As("admin");
        foreach (var (code, name) in new[] { ("47.01", "Cắt ruột thừa nội soi"), ("47.09", "Cắt ruột thừa khác"), ("51.23", "Cắt túi mật nội soi"),
                     ("53.00", "Phẫu thuật thoát vị bẹn một bên"), ("79.36", "Nắn và cố định trong xương chày, xương mác"), ("86.59", "Khâu da và mô dưới da") })
            if (!await _db.ProcedureCodes.AnyAsync(p => p.Code == code)) _db.ProcedureCodes.Add(new ProcedureCode { Code = code, Name = name });

        var service = await _db.Services.FirstAsync(s => s.Code == "22.0120.1370");
        var effective = new DateTime(DateTime.Today.Year + 1, 1, 1);
        if (!await _db.PriceSchedules.AnyAsync(p => p.ServiceItemId == service.Id && p.EffectiveFrom == effective))
            _db.PriceSchedules.Add(new PriceSchedule
            {
                ServiceItemId = service.Id, EffectiveFrom = effective, BhytPrice = Math.Round(service.BhytPrice * 1.08m / 100) * 100,
                FeePrice = Math.Round(service.FeePrice * 1.08m / 100) * 100, CreatedById = _users["admin"].Id
            });

        var added = new List<Drug>();
        foreach (var (code, name, ingredient, strength, unit, route, price) in new[]
                 {
                     ("GN.001", "Morphin 10mg/ml", "Morphin hydroclorid", "10mg/1ml", "Ống", "Tiêm", 6_800m),
                     ("HT.001", "Diazepam 5mg", "Diazepam", "5mg", "Viên", "Uống", 650m)
                 })
            if (!_drugs.ContainsKey(code))
            {
                var drug = new Drug { Code = code, Name = name, ActiveIngredient = ingredient, Strength = strength, Unit = unit, Route = route, Price = price,
                    Manufacturer = "Việt Nam", MinStock = 20, IsControlled = true };
                _db.Drugs.Add(_drugs[code] = drug);
                added.Add(drug);
            }
        await _db.SaveChangesAsync();
        if (added.Count == 0) return;

        As("duoc");
        var supplier = await _db.Suppliers.OrderBy(s => s.Code).FirstAsync();
        await S<PharmacyService>().ReceiveAsync(_warehouses["KHO-C"].Id, supplier.Id, "HĐ 0002051",
            added.Select(d => new ReceiptLineInput(d.Id, "GN2601", DateTime.Today.AddMonths(18), 200, Math.Round(d.Price * 0.85m, 0))).ToList(), "Nhập thuốc kiểm soát đặc biệt");
    }

    /// <summary>Một phiếu đã cấp có hoàn trả, một phiếu chờ cấp</summary>
    private async Task RequisitionsAsync()
    {
        As("duoc");
        var morphine = _drugs["GN.001"].Id;
        var diazepam = _drugs["HT.001"].Id;
        var surgery = await S<RequisitionService>().CreateAsync(_departments["K19"].Id, new[] { (morphine, 20m), (diazepam, 30m) }, "Cơ số tủ trực phòng mổ");
        As("duoc");
        await S<RequisitionService>().IssueAsync(surgery.Id, _warehouses["KHO-C"].Id);
        As("duoc");
        var issue = await _db.Requisitions.Where(r => r.Id == surgery.Id).Select(r => r.StockTransactionId!.Value).SingleAsync();
        var line = await _db.StockLines.FirstAsync(l => l.StockTransactionId == issue && l.DrugId == morphine);
        await S<RequisitionService>().ReturnAsync(surgery.Id, new Dictionary<int, decimal> { [line.Id] = 4 });

        As("duoc");
        await S<RequisitionService>().CreateAsync(_departments["K03"].Id, new[] { (_drugs["40.900"].Id, 40m), (_drugs["VT.001"].Id, 100m) }, "Bổ sung tủ trực khoa Nội");
    }

    private async Task FormAsync(int? encounterId, string user, string type, params (string Key, string Value)[] values)
    {
        // Bệnh án đã ký bị khóa: bỏ qua thay vì hủy chữ ký chỉ để thêm dữ liệu mẫu
        if (encounterId == null || await _db.EncounterSignatures.AnyAsync(s => s.EncounterId == encounterId && s.RevokedAt == null)) return;
        As(user);
        await S<ClinicalFormService>().SaveAsync(encounterId.Value, 0, type, values.ToDictionary(v => v.Key, v => (string?)v.Value));
    }

    private async Task ClinicalFormsAsync()
    {
        var now = DateTime.Now.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string Day(int offset) => DateTime.Today.AddDays(offset).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var inpatient = await EncounterOfAsync("Huỳnh Văn Tám");
        await FormAsync(inpatient, "dieuduong", "CHAMSOC", ("at", now), ("level", "Cấp II"), ("condition", "Tỉnh, còn khó thở nhẹ khi gắng sức, SpO2 95%."),
            ("care", "Cho thở oxy 2 lít/phút, khí dung, hướng dẫn tập thở."), ("evaluation", "Đỡ khó thở, ăn được."));
        await FormAsync(inpatient, "bsnoitru", "HOICHAN", ("at", now), ("chair", "Trưởng khoa Nội"), ("secretary", "Bác sĩ điều trị"),
            ("members", "Bác sĩ khoa Nội, bác sĩ khoa Hồi sức"), ("summary", "Người bệnh đợt cấp COPD, đáp ứng chậm với điều trị ban đầu."),
            ("opinions", "Thống nhất đổi kháng sinh nếu 48 giờ không cải thiện."), ("conclusion", "Tiếp tục điều trị tại khoa, theo dõi khí máu."));

        var operated = await EncounterOfAsync("Nguyễn Thị Tuyết");
        await FormAsync(operated, "bsngoai", "GAYME", ("asa", "ASA II"), ("airway", "II"), ("history", "Không tiền sử gây mê. Không dị ứng đã biết."),
            ("fasting", "true"), ("method", "Mê nội khí quản"), ("risk", "Trào ngược: đặt nội khí quản nhanh."));
        await FormAsync(operated, "bsngoai", "CAMDOAN", ("procedure", "Phẫu thuật nội soi"), ("risks", "Chảy máu, nhiễm trùng, chuyển mổ mở."),
            ("signer", "Người nhà người bệnh (dữ liệu mẫu)"), ("relation", "Vợ, chồng"), ("decision", "Đồng ý thực hiện"));

        await FormAsync(await EncounterOfAsync("Hoàng Thị Chuyển"), "bsnoi", "CHUYENVIEN", ("to", "Bệnh viện tuyến trên (79024)"), ("reason", "Đủ điều kiện chuyển tuyến"),
            ("clinical", "Đau thắt ngực khi gắng sức, mạch 108."), ("results", "ST chênh xuống ở V4–V6."), ("treatment", "Aspirin, nitrat ngậm dưới lưỡi."),
            ("state", "Tỉnh, huyết động ổn định."), ("transport", "Xe cấp cứu"), ("escort", "Điều dưỡng khoa Cấp cứu"));
        await FormAsync(await EncounterOfAsync("Triệu Văn Tuyến"), "bsnoi", "NGHIOM", ("workplace", "Công ty mẫu (dữ liệu giả)"), ("from", Day(0)), ("to", Day(2)),
            ("method", "Điều trị ngoại trú, nghỉ ngơi."));
        await FormAsync(await EncounterOfAsync("Đoàn Văn Thận"), "bsnoi", "ADR", ("drug", "Metformin 850mg"), ("lot", "Không rõ"), ("onset", now),
            ("reaction", "Buồn nôn, tiêu chảy sau khi uống thuốc."), ("severity", "Không nghiêm trọng"), ("action", "Giảm liều, uống sau ăn."), ("outcome", "Đang hồi phục"));
    }

    private async Task AdministrationsAsync()
    {
        As("admin");
        var items = await _db.PrescriptionItems.AsNoTracking()
            .Where(i => i.Prescription!.Type == PrescriptionType.Inpatient && i.Prescription.Status == PrescriptionStatus.Dispensed
                && i.Prescription.Encounter!.Status == EncounterStatus.Admitted)
            .OrderBy(i => i.Id).Take(4)
            .Select(i => new { i.Id, i.Prescription!.EncounterId, i.Prescription.Encounter!.Patient!.Code })
            .ToListAsync();
        for (var n = 0; n < items.Count; n++)
        {
            As("dieuduong");
            var refused = n == 2;
            await S<MarService>().RecordAsync(items[n].EncounterId, items[n].Id, 1, refused ? AdministrationStatus.Refused : AdministrationStatus.Given,
                items[n].Code, refused ? "Người bệnh xin hoãn do buồn nôn" : null);
        }
    }

    /// <summary>Một ca đã chốt gồm các phiếu thu hôm nay và một ca đang mở</summary>
    private async Task CashShiftsAsync()
    {
        var cashier = As("thungan");
        if (await _db.CashShifts.AnyAsync(s => s.CashierId == cashier.Id)) return;
        var shift = await S<CashShiftService>().OpenAsync(1_000_000);
        shift.OpenedAt = DateTime.Today;
        await _db.SaveChangesAsync();
        var (cash, _, _) = await S<CashShiftService>().TotalsAsync(shift);
        // Ngày có hoàn tạm ứng lớn hơn số thu thì tiền đầu ca phải đủ để chi
        if (cash < 0) shift.OpeningFloat = Math.Ceiling(-cash / 1_000_000) * 1_000_000 + 1_000_000;
        await _db.SaveChangesAsync();
        await S<CashShiftService>().CloseAsync(shift.OpeningFloat + cash, "Chốt ca dữ liệu mẫu");

        As("thungan");
        var receipt = await _db.Payments.Where(p => !p.IsCancelled && p.InvoiceNo == null).OrderByDescending(p => p.Id).FirstOrDefaultAsync();
        if (receipt != null) receipt.InvoiceNo = "1C26TAA-0000123";
        await _db.SaveChangesAsync();
        await S<CashShiftService>().OpenAsync(500_000);
    }

    private async Task RejectionsAsync()
    {
        var user = As("giamdinh");
        var records = await _db.Encounters.AsNoTracking().Where(e => e.BhytBatchId != null && e.InsurancePays > 0).OrderBy(e => e.Id).Take(2).ToListAsync();
        for (var n = 0; n < records.Count; n++)
            _db.BhytRejections.Add(new BhytRejection
            {
                EncounterId = records[n].Id, Amount = Math.Round(records[n].InsurancePays * 0.1m, 0), RecordedById = user.Id,
                Reason = n == 0 ? "Chỉ định xét nghiệm vượt mức cần thiết" : "Thiếu kết quả cận lâm sàng kèm theo",
                Status = n == 0 ? RejectionStatus.Open : RejectionStatus.Recovered,
                Response = n == 0 ? null : "Đã bổ sung kết quả và được chấp nhận thanh toán"
            });
        await _db.SaveChangesAsync();
    }

    private async Task ArchivesAsync()
    {
        var user = As("admin");
        var records = await _db.Encounters.AsNoTracking().Where(e => e.Status == EncounterStatus.Settled && !_db.Archives.Any(a => a.EncounterId == e.Id))
            .OrderByDescending(e => e.Type).ThenBy(e => e.Id).Take(3).ToListAsync();
        for (var n = 0; n < records.Count; n++)
        {
            var archive = new MedicalArchive
            {
                EncounterId = records[n].Id, ArchiveNo = $"LT{DateTime.Today:yyMMdd}{n + 901:000}", Location = $"Kho A – kệ 2 – hộp {n + 1}",
                ArchivedAt = DateTime.Now, ArchivedById = user.Id
            };
            // Một lượt mượn quá hạn và một lượt đã trả
            if (n == 0) archive.Loans.Add(new ArchiveLoan { Borrower = "Khoa Nội tổng hợp", Purpose = "Bình bệnh án", BorrowedAt = DateTime.Now.AddDays(-10), DueAt = DateTime.Today.AddDays(-3) });
            if (n == 1) archive.Loans.Add(new ArchiveLoan { Borrower = "Phòng Kế hoạch tổng hợp", Purpose = "Đối chiếu giám định BHYT", BorrowedAt = DateTime.Now.AddDays(-5), DueAt = DateTime.Today, ReturnedAt = DateTime.Now.AddDays(-1) });
            _db.Archives.Add(archive);
        }
        await _db.SaveChangesAsync();
    }

    /// <summary>Hai hồ sơ cùng họ tên, ngày sinh để thử gộp hồ sơ</summary>
    private async Task DuplicatesAsync()
    {
        var first = await NewPatientAsync("Lương Thị Trùng", 48, Gender.Female);
        var second = await NewPatientAsync("Lương Thị Trùng", 48, Gender.Female, allergies: "Penicillin");
        As("tiepdon");
        var born = await _db.Patients.Where(p => p.Id == first.PatientId).Select(p => p.DateOfBirth).SingleAsync();
        (await _db.Patients.FirstAsync(p => p.Id == second.PatientId)).DateOfBirth = born;
        await _db.SaveChangesAsync();
    }
}
