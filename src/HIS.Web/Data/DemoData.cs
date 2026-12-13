using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Data;

/// <summary>
/// Dữ liệu phát sinh mẫu cho mọi nghiệp vụ, để trình diễn và dùng thử: <c>dotnet HIS.Web.dll seed-demo</c>.
/// Đi qua đúng các service nghiệp vụ (tồn kho, chi phí, BHYT, ngày giường được tính thật), trong một giao dịch duy nhất.
/// Chỉ chạy khi CSDL chưa có hồ sơ khám nào. Toàn bộ người bệnh, số thẻ, số điện thoại là giả.
/// Chữ ký bệnh án trong dữ liệu mẫu do trình nạp tạo, không qua bước nhập mật khẩu.
/// </summary>
public partial class DemoData
{
    private const string Marker = "Nạp dữ liệu mẫu";
    private const string ExtrasMarker = "Nạp dữ liệu mẫu bổ sung";

    public static async Task<bool> RunAsync(IServiceProvider root, ILogger logger)
    {
        await using var scope = root.CreateAsyncScope();
        var demo = new DemoData(scope.ServiceProvider);
        var db = demo._db;
        var empty = !await db.Encounters.AnyAsync();
        // CSDL đã có hồ sơ thì chỉ được bổ sung khi chính trình nạp này tạo ra chúng, và mỗi phần chỉ một lần
        var hasExtras = !empty && await db.AuditLogs.AnyAsync(a => a.Action == ExtrasMarker);
        var hasWaves = !empty && await db.AuditLogs.AnyAsync(a => a.Action == WavesMarker);
        var hasWave4 = !empty && await db.AuditLogs.AnyAsync(a => a.Action == Wave4Marker);
        if (!empty && (!await db.AuditLogs.AnyAsync(a => a.Action == Marker) || (hasExtras && hasWaves && hasWave4)))
        {
            logger.LogError("CSDL đã có hồ sơ khám và không còn phần dữ liệu mẫu nào để nạp.");
            return false;
        }
        await using var tx = await db.Database.BeginTransactionAsync();
        if (empty) await demo.LoadAsync();
        if (!hasExtras) await demo.ExtrasAsync();
        if (!hasWaves) await demo.WavesAsync();
        if (!hasWave4) await demo.Wave4Async();
        await tx.CommitAsync();
        logger.LogInformation("Đã nạp dữ liệu mẫu: {Encounters} hồ sơ khám, {Patients} người bệnh.",
            await db.Encounters.CountAsync(), await db.Patients.CountAsync());
        logger.LogInformation("Cổng người bệnh (cần HIS_PORTAL_ENABLED=true), mật khẩu mẫu {Password}:{Lines}",
            PortalPassword, string.Concat(demo._portalNotes.Select(n => Environment.NewLine + "  " + n)));
        return true;
    }

    private readonly IServiceProvider _sp;
    private readonly HisDbContext _db;
    private Dictionary<string, AppUser> _users = new();
    private Dictionary<string, Drug> _drugs = new();
    private Dictionary<string, ServiceItem> _services = new();
    private Dictionary<string, Room> _rooms = new();
    private Dictionary<string, Department> _departments = new();
    private Dictionary<string, Warehouse> _warehouses = new();
    private readonly Random _random = new(2026);
    private int _patientNo;

    private DemoData(IServiceProvider sp) { _sp = sp; _db = sp.GetRequiredService<HisDbContext>(); }

    private T S<T>() where T : notnull => _sp.GetRequiredService<T>();

    /// <summary>Bắt đầu một "thao tác" mới dưới tên một tài khoản mẫu (như một request riêng)</summary>
    private AppUser As(string username)
    {
        _db.ChangeTracker.Clear();
        var u = _users[username];
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.Id.ToString()), new(ClaimTypes.Name, u.Username),
            new(ClaimTypes.Role, u.Role), new(ClaimsExtensions.FullNameClaim, u.DisplayName)
        };
        if (u.DepartmentId.HasValue) claims.Add(new Claim(ClaimsExtensions.DepartmentClaim, u.DepartmentId.Value.ToString()));
        S<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "demo")) };
        return u;
    }

    private Task<Encounter> Enc(int id) => _db.Encounters.FirstAsync(e => e.Id == id);

    private async Task LoadCatalogAsync()
    {
        _db.ChangeTracker.Clear();
        _users = await _db.Users.AsNoTracking().ToDictionaryAsync(u => u.Username);
        _drugs = await _db.Drugs.AsNoTracking().ToDictionaryAsync(d => d.Code);
        _services = await _db.Services.AsNoTracking().ToDictionaryAsync(s => s.Code);
        _rooms = await _db.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Code);
        _departments = await _db.Departments.AsNoTracking().ToDictionaryAsync(d => d.Code);
        _warehouses = await _db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Code);
    }

    private async Task LoadAsync()
    {
        await LoadCatalogAsync();
        var missing = new[] { "admin", "tiepdon", "bsnoi", "bsnoitru", "bsngoai", "dieuduong", "xetnghiem", "cdha", "duoc", "thungan", "giamdinh" }
            .Where(u => !_users.ContainsKey(u)).ToList();
        if (missing.Count > 0) throw new BusinessException("Dữ liệu mẫu cần các tài khoản gốc, còn thiếu: " + string.Join(", ", missing));

        As("admin");
        await S<AuditService>().LogAsync(Marker, detail: "Các hồ sơ, chữ ký, phiếu sau mục này là dữ liệu giả để trình diễn");

        await EnsureCatalogAsync();
        await PharmacyAsync();
        await OutpatientHistoryAsync();
        await SurgeryAsync();
        await InpatientAsync();
        await BhytBatchAsync();
        await TodayAsync();
        As("admin");
    }

    // ------------------------------------------------------------ Danh mục còn thiếu
    /// <summary>CSDL khởi tạo từ bản cũ không có vật tư y tế và phòng mổ / thủ thuật: bổ sung đúng các mục còn thiếu</summary>
    private async Task EnsureCatalogAsync()
    {
        As("admin");
        foreach (var (code, name, department) in new[] { ("PM01", "Phòng mổ 1", "K19"), ("PTT01", "Phòng thủ thuật Cấp cứu", "K02") })
            if (!_rooms.ContainsKey(code))
                _db.Rooms.Add(_rooms[code] = new Room { Code = code, Name = name, DepartmentId = _departments[department].Id, Type = RoomType.Operating });

        var added = new List<Drug>();
        foreach (var (code, name, kind, unit, price) in new[] { ("VT.001", "Bơm tiêm 5ml", "Bơm kim tiêm", "Cái", 900m), ("VT.002", "Găng tay phẫu thuật vô khuẩn", "Găng tay", "Đôi", 4_500m),
                     ("VT.003", "Chỉ khâu tiêu 3/0", "Chỉ khâu", "Sợi", 38_000m), ("VT.004", "Gạc vô khuẩn 10x10cm", "Bông băng gạc", "Miếng", 1_100m) })
            if (!_drugs.ContainsKey(code))
            {
                var supply = new Drug { Code = code, Name = name, ActiveIngredient = kind, Unit = unit, Price = price, Manufacturer = "Việt Nam", MinStock = 100, IsSupply = true };
                _db.Drugs.Add(_drugs[code] = supply);
                added.Add(supply);
            }
        await _db.SaveChangesAsync();
        if (added.Count == 0) return;

        As("duoc");
        var supplier = await _db.Suppliers.OrderBy(s => s.Code).FirstAsync();
        await S<PharmacyService>().ReceiveAsync(_warehouses["KHO-C"].Id, supplier.Id, "HĐ 0001990",
            added.Select(d => new ReceiptLineInput(d.Id, "VT2601", DateTime.Today.AddMonths(24), 1000, Math.Round(d.Price * 0.85m, 0))).ToList(), "Nhập vật tư đầu kỳ");
        foreach (var warehouse in new[] { "KHO-NGT", "KHO-NT" })
        {
            As("duoc");
            await S<PharmacyService>().TransferAsync(_warehouses["KHO-C"].Id, _warehouses[warehouse].Id,
                added.Select(d => new QtyLineInput(d.Id, 200)).ToList(), "Cấp vật tư cho kho cấp phát");
        }
    }

    // ------------------------------------------------------------ DƯỢC: đấu thầu, nhập, chuyển kho, kiểm kê, xuất hủy
    private async Task PharmacyAsync()
    {
        As("duoc");
        var suppliers = await _db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Code);
        _db.TenderContracts.Add(new TenderContract
        {
            Number = "HĐT-01/2026", SupplierId = suppliers["NCC01"].Id, DecisionNo = "QĐ 125/QĐ-BV",
            ValidFrom = new DateTime(DateTime.Today.Year, 1, 1), ValidTo = DateTime.Today.AddMonths(9),
            Items = { new TenderItem { DrugId = _drugs["40.1"].Id, Quantity = 20_000, UnitPrice = 320 },
                      new TenderItem { DrugId = _drugs["40.48"].Id, Quantity = 10_000, UnitPrice = 800 } }
        });
        await _db.SaveChangesAsync();

        var main = _warehouses["KHO-C"].Id;
        ReceiptLineInput Line(string code, string lot, int days, decimal qty, decimal cost) => new(_drugs[code].Id, lot, DateTime.Today.AddDays(days), qty, cost);
        await S<PharmacyService>().ReceiveAsync(main, suppliers["NCC01"].Id, "HĐ 0002201",
            new[] { Line("40.1", "PC2607", 540, 3000, 300), Line("40.48", "AM2606", 420, 1000, 765) }, "Nhập theo hợp đồng thầu");
        As("duoc");
        await S<PharmacyService>().ReceiveAsync(main, suppliers["NCC02"].Id, "HĐ 0005518",
            new[] { Line("40.312", "AL2605", 45, 2000, 210), Line("40.950", "OR2604", 20, 200, 1000), Line("VT.001", "BT2601", 700, 1000, 800) }, "Nhập ngoài thầu");
        As("duoc");
        await S<PharmacyService>().TransferAsync(main, _warehouses["KHO-NGT"].Id, new[] { new QtyLineInput(_drugs["40.1"].Id, 500), new QtyLineInput(_drugs["40.312"].Id, 300) }, "Bổ sung tủ cấp phát");
        As("duoc");
        var lot = await _db.DrugLots.Where(l => l.WarehouseId == main && l.DrugId == _drugs["40.677"].Id).OrderBy(l => l.ExpiryDate).FirstAsync();
        await S<PharmacyService>().AdjustAsync(lot.Id, lot.Quantity - 6, "Kiểm kê tháng: thiếu do vỡ vỉ");
        As("duoc");
        var damaged = await _db.DrugLots.FirstAsync(l => l.WarehouseId == main && l.LotNo == "OR2604");
        await S<PharmacyService>().DisposeAsync(damaged.Id, "Xuất hủy: lô bị ẩm trong kho");
    }

    // ------------------------------------------------------------ Thao tác dùng chung
    private async Task<(int Id, int PatientId)> NewPatientAsync(string name, int age, Gender gender, string ethnicity = "Kinh", string? allergies = null)
    {
        As("tiepdon");
        var n = ++_patientNo;
        var p = await S<ReceptionService>().SavePatientAsync(new Patient
        {
            FullName = name, DateOfBirth = DateTime.Today.AddYears(-age).AddDays(-_random.Next(20, 330)), Gender = gender, Ethnicity = ethnicity,
            Phone = $"0900000{n:000}", IdentityNo = age >= 14 ? $"0790000{n:00000}" : null, Allergies = allergies,
            Address = $"{n * 7} Đường số {n % 9 + 1}, TP. Hồ Chí Minh",
            RelativeName = age < 16 ? "Người giám hộ" : null, RelativePhone = age < 16 ? $"0900000{n:000}" : null
        });
        return (n, p.Id);
    }

    /// <summary>Tiếp đón. card = 3 ký tự đầu thẻ BHYT (đối tượng + mức hưởng), null = thu phí</summary>
    private async Task<int> ReceiveAsync((int No, int PatientId) patient, string room, string examService, string reason, string? card = null,
        bool rightRoute = true, bool emergency = false)
    {
        As("tiepdon");
        var p = await _db.Patients.FirstAsync(x => x.Id == patient.PatientId);
        var input = card == null
            ? new ReceptionInput(PatientCategory.Fee, null, null, null, null, true, null, emergency, _rooms[room].Id, _services[examService].Id, reason)
            : new ReceptionInput(PatientCategory.Bhyt, $"{card}79{patient.No:0000000000}", rightRoute ? "79999" : "79024",
                new DateTime(DateTime.Today.Year - 1, 1, 1), new DateTime(DateTime.Today.Year + 1, 12, 31), rightRoute, null, emergency,
                _rooms[room].Id, _services[examService].Id, reason);
        return (await S<ReceptionService>().ReceiveAsync(p, input)).Id;
    }

    private async Task VitalsAsync(int id, int pulse = 82, decimal temperature = 36.8m, int systolic = 120, int diastolic = 75, int respiratory = 18, int spo2 = 98, decimal weight = 58)
    {
        As("dieuduong");
        await S<ClinicalService>().AddVitalsAsync(await Enc(id), new VitalSign
        {
            Pulse = pulse, Temperature = temperature, Systolic = systolic, Diastolic = diastolic, RespiratoryRate = respiratory, SpO2 = spo2, Weight = weight, Height = 162
        });
    }

    private async Task ExamineAsync(int id, string doctor, string icd, string diagnosis, string examination, string? secondary = null)
    {
        As(doctor);
        var clinical = S<ClinicalService>();
        var enc = await Enc(id);
        await clinical.StartExamAsync(enc);
        enc.Examination = examination;
        enc.History = "Khởi phát vài ngày nay.";
        var icdId = (await _db.Icds.FirstAsync(i => i.Code == icd)).Id;
        await clinical.SaveDiagnosisAsync(enc, icdId, secondary, diagnosis);
    }

    private async Task OrderAsync(int id, string doctor, params string[] codes)
    {
        As(doctor);
        await S<ClinicalService>().OrderServicesAsync(await Enc(id), codes.Select(c => _services[c].Id).ToList(), null);
    }

    private async Task PrepayAsync(int id)
    {
        As("thungan");
        var ids = await _db.Charges.Where(c => c.EncounterId == id && !c.IsCancelled && c.PrepaymentId == null).Select(c => c.Id).ToListAsync();
        await S<BillingService>().PrepayAsync(await Enc(id), ids, PaymentMethod.Cash);
    }

    private static readonly Dictionary<string, string> NormalValues = new()
    {
        ["WBC"] = "7.2", ["RBC"] = "4.6", ["HGB"] = "138", ["HCT"] = "42", ["PLT"] = "246", ["NEU"] = "61", ["GLU"] = "5.3", ["HBA1C"] = "5.6",
        ["CHOL"] = "4.6", ["TG"] = "1.4", ["HDL"] = "1.2", ["LDL"] = "2.9", ["AST"] = "26", ["ALT"] = "23", ["URE"] = "5.1", ["CRE"] = "84",
        ["PRO"] = "Âm tính", ["GLU-U"] = "Âm tính", ["LEU"] = "Âm tính", ["NIT"] = "Âm tính", ["CRP"] = "3", ["NS1"] = "Âm tính"
    };

    /// <summary>Trả kết quả các chỉ định xét nghiệm, chẩn đoán hình ảnh, thăm dò chức năng còn chờ</summary>
    private async Task ResultsAsync(int id, bool approve = true, Dictionary<string, string>? abnormal = null, string? conclusion = null)
    {
        As("xetnghiem");
        var items = await _db.OrderItems.AsNoTracking().Include(i => i.ServiceItem)
            .Where(i => i.ServiceOrder!.EncounterId == id && i.Status == OrderItemStatus.Ordered && i.ServiceItem!.Group != ServiceGroup.Procedure)
            .ToListAsync();
        foreach (var x in items)
        {
            var lab = x.ServiceItem!.Group == ServiceGroup.Lab;
            As(lab ? "xetnghiem" : "cdha");
            var item = await _db.OrderItems.FirstAsync(i => i.Id == x.Id);
            var enc = await Enc(id);
            if (lab)
            {
                var values = (await _db.LabParameters.Where(p => p.ServiceItemId == item.ServiceItemId).ToListAsync())
                    .ToDictionary(p => p.Id, p => (string?)(abnormal?.GetValueOrDefault(p.Code) ?? NormalValues.GetValueOrDefault(p.Code, "Âm tính")));
                await S<ParaclinicalService>().SaveLabAsync(item, enc, values, conclusion, approve);
            }
            else
                await S<ParaclinicalService>().SaveImagingAsync(item, enc, "Hình ảnh trong giới hạn quan sát được, không thấy tổn thương khu trú.",
                    conclusion ?? "Chưa phát hiện bất thường.", approve);
        }
    }

    private async Task PrescribeAsync(int id, string doctor, bool acceptWarnings, params (string Code, decimal Qty, string Dosage)[] lines)
    {
        As(doctor);
        await S<ClinicalService>().PrescribeAsync(await Enc(id), lines.Select(l => new PrescriptionLineInput(_drugs[l.Code].Id, l.Qty, l.Dosage)).ToList(), 5, null, acceptWarnings);
    }

    private async Task FinishAsync(int id, string doctor)
    {
        As(doctor);
        await S<ClinicalService>().FinishExamAsync(await Enc(id), TreatmentResult.Improved, DischargeType.Normal, null,
            "Ổn định, điều trị ngoại trú.", "Uống thuốc đúng đơn, tái khám khi nặng hơn.");
    }

    private async Task SettleAsync(int id, PaymentMethod method = PaymentMethod.Cash)
    {
        As("thungan");
        await S<BillingService>().SettleAsync(await Enc(id), method);
    }

    private async Task DispenseAsync(int id)
    {
        As("duoc");
        var ids = await _db.Prescriptions.Where(p => p.EncounterId == id && p.Status == PrescriptionStatus.Pending).Select(p => p.Id).ToListAsync();
        foreach (var rxId in ids)
        {
            As("duoc");
            var rx = await _db.Prescriptions.Include(p => p.Encounter).Include(p => p.Items).ThenInclude(i => i.Drug).FirstAsync(p => p.Id == rxId);
            await S<PharmacyService>().DispenseAsync(rx);
        }
    }

    private async Task SignAsync(int id, string doctor)
    {
        var user = As(doctor);
        await S<RecordService>().SignAsync(await Enc(id), user);
    }

    private async Task ConsentAsync(int patientId)
    {
        As("tiepdon");
        await S<RecordService>().RecordConsentAsync(patientId, true, "Ký phiếu giấy", null);
    }

    /// <summary>
    /// Lùi mọi mốc thời gian của một hồ sơ về trước, và giãn các bước cho giống thực tế (chờ khám, chờ kết quả).
    /// Phải gọi trước khi ký bệnh án vì chữ ký bao gồm các mốc này.
    /// </summary>
    private async Task BackdateAsync(int id, int days, bool spread = true)
    {
        _db.ChangeTracker.Clear();
        var d = TimeSpan.FromDays(days);
        TimeSpan Before(int minutes) => d + TimeSpan.FromMinutes(spread ? minutes : 0);
        var received = Before(100 + _random.Next(8, 45));
        TimeSpan exam = Before(95), started = Before(80), result = Before(_random.Next(20, 60)), end = Before(15), settle = Before(8);

        await _db.Encounters.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(e => e.ReceivedAt, e => e.ReceivedAt - received).SetProperty(e => e.ExamStartedAt, e => e.ExamStartedAt - exam)
            .SetProperty(e => e.AdmittedAt, e => e.AdmittedAt - d).SetProperty(e => e.EndedAt, e => e.EndedAt - end)
            .SetProperty(e => e.SettledAt, e => e.SettledAt - settle));
        await _db.Vitals.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.MeasuredAt, x => x.MeasuredAt - exam));
        await _db.Charges.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrderedAt, x => x.OrderedAt - exam));
        await _db.ServiceOrders.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrderedAt, x => x.OrderedAt - exam));
        await _db.OrderItems.Where(x => x.ServiceOrder!.EncounterId == id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.StartedAt, x => x.StartedAt - started).SetProperty(x => x.ResultAt, x => x.ResultAt - result));
        await _db.Prescriptions.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.PrescribedAt, x => x.PrescribedAt - end).SetProperty(x => x.DispensedAt, x => x.DispensedAt - d));
        await _db.Payments.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PaidAt, x => x.PaidAt - settle));
        await _db.StockTransactions.Where(x => x.EncounterId == id || _db.Prescriptions.Any(p => p.Id == x.PrescriptionId && p.EncounterId == id))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Date, x => x.Date - d));
        await _db.TreatmentNotes.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.NoteAt, x => x.NoteAt - d));
        await _db.BedAssignments.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.FromAt, x => x.FromAt - d).SetProperty(x => x.ToAt, x => x.ToAt - d));
        await _db.DepartmentTransfers.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.At, x => x.At - d));
        await _db.Surgeries.Where(x => x.EncounterId == id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.ScheduledAt, x => x.ScheduledAt - d).SetProperty(x => x.StartedAt, x => x.StartedAt - started)
            .SetProperty(x => x.EndedAt, x => x.EndedAt - result));
    }

    // ------------------------------------------------------------ NGOẠI TRÚ ĐÃ HOÀN TẤT (trải trong khoảng 6 tuần)
    private async Task OutpatientHistoryAsync()
    {
        // Hồ sơ BHYT quyết toán trong tháng này để lập được lô XML
        int ThisMonth(int days) => Math.Min(days, DateTime.Today.Day - 1);

        var cases = new[]
        {
            (Name: "Đỗ Văn Hưng", Age: 58, G: Gender.Male, Ethnic: "Kinh", Card: (string?)"HT3", Room: "PK01", Exam: "02.1896", Icd: "I10", Dx: "Tăng huyết áp", Days: 12,
                Labs: new[] { "23.0041.1506", "23.0051.1494", "02.0085.1778" }, Rx: new[] { ("40.312", 30m, "Ngày 1 viên buổi sáng"), ("40.420", 30m, "Ngày 1 viên buổi tối") },
                Abnormal: (Dictionary<string, string>?)new() { ["CHOL"] = "6.4", ["LDL"] = "4.3" }),
            (Name: "Lý Thị Hoa", Age: 49, G: Gender.Female, Ethnic: "Hoa", Card: (string?)"DN4", Room: "PK02", Exam: "02.1896", Icd: "E11.9", Dx: "Đái tháo đường type 2", Days: 9,
                Labs: new[] { "23.0075.1494", "23.0083.1523", "23.0051.1494" }, Rx: new[] { ("40.400", 60m, "Ngày 2 lần, mỗi lần 1 viên sau ăn") },
                Abnormal: (Dictionary<string, string>?)new() { ["GLU"] = "9.8", ["HBA1C"] = "8.1" }),
            (Name: "Nông Văn Tú", Age: 34, G: Gender.Male, Ethnic: "Tày", Card: (string?)"DN4", Room: "PK01", Exam: "02.1896", Icd: "J20.9", Dx: "Viêm phế quản cấp", Days: 7,
                Labs: new[] { "22.0120.1370", "18.0119.0028" }, Rx: new[] { ("40.86", 10m, "Ngày 2 lần, mỗi lần 1 viên"), ("40.1", 10m, "Uống 1 viên khi sốt") },
                Abnormal: (Dictionary<string, string>?)new() { ["WBC"] = "12.6", ["NEU"] = "79" }),
            (Name: "Thạch Thị Sa Ly", Age: 27, G: Gender.Female, Ethnic: "Khơ-me", Card: (string?)"HN2", Room: "PK02", Exam: "02.1896", Icd: "K29.7", Dx: "Viêm dạ dày", Days: 4,
                Labs: new[] { "18.0001.0001" }, Rx: new[] { ("40.677", 14m, "Ngày 1 viên trước ăn sáng"), ("40.700", 15m, "Ngày 3 lần trước ăn") },
                Abnormal: (Dictionary<string, string>?)null),
            (Name: "Lê Hoàng Phúc", Age: 8, G: Gender.Male, Ethnic: "Kinh", Card: (string?)"TE1", Room: "PK04", Exam: "03.1899", Icd: "J02.9", Dx: "Viêm họng cấp", Days: 3,
                Labs: new[] { "22.0120.1370" }, Rx: new[] { ("40.1", 10m, "Uống nửa viên khi sốt trên 38,5°C"), ("40.20", 5m, "Ngày 1 viên buổi tối") },
                Abnormal: (Dictionary<string, string>?)null),
            (Name: "Trương Văn Lợi", Age: 66, G: Gender.Male, Ethnic: "Kinh", Card: (string?)"HT3", Room: "PK01", Exam: "02.1896", Icd: "M17.9", Dx: "Thoái hóa khớp gối", Days: 1,
                Labs: Array.Empty<string>(), Rx: new[] { ("40.1", 20m, "Ngày 2 lần, mỗi lần 1 viên khi đau") }, Abnormal: (Dictionary<string, string>?)null),
            (Name: "Mai Thị Ngọc", Age: 31, G: Gender.Female, Ethnic: "Mường", Card: (string?)null, Room: "PK02", Exam: "02.1896", Icd: "N39.0", Dx: "Nhiễm trùng tiết niệu", Days: 41,
                Labs: new[] { "23.0206.1596" }, Rx: new[] { ("40.86", 14m, "Ngày 2 lần, mỗi lần 1 viên") },
                Abnormal: (Dictionary<string, string>?)new() { ["LEU"] = "Dương tính", ["NIT"] = "Dương tính" }),
            (Name: "Bùi Quang Vinh", Age: 45, G: Gender.Male, Ethnic: "Kinh", Card: (string?)null, Room: "PK01", Exam: "02.1896", Icd: "K76.0", Dx: "Gan nhiễm mỡ", Days: 27,
                Labs: new[] { "23.0019.1493", "18.0001.0001" }, Rx: new[] { ("40.420", 30m, "Ngày 1 viên buổi tối") },
                Abnormal: (Dictionary<string, string>?)new() { ["AST"] = "58", ["ALT"] = "77" }),
            (Name: "Hồ Thị Yến", Age: 23, G: Gender.Female, Ethnic: "Kinh", Card: (string?)null, Room: "PK02", Exam: "02.1896", Icd: "J00", Dx: "Cảm thường", Days: 19,
                Labs: Array.Empty<string>(), Rx: new[] { ("40.1", 10m, "Uống 1 viên khi sốt"), ("40.20", 7m, "Ngày 1 viên buổi tối") }, Abnormal: (Dictionary<string, string>?)null),
            (Name: "Phan Văn Sơn", Age: 52, G: Gender.Male, Ethnic: "Chăm", Card: (string?)"GD4", Room: "PK01", Exam: "02.1896", Icd: "M10.9", Dx: "Bệnh gút", Days: 2,
                Labs: new[] { "23.0051.1494" }, Rx: new[] { ("40.1", 20m, "Ngày 3 lần, mỗi lần 1 viên") }, Abnormal: (Dictionary<string, string>?)null)
        };

        var i = 0;
        foreach (var c in cases)
        {
            var patient = await NewPatientAsync(c.Name, c.Age, c.G, c.Ethnic);
            var id = await ReceiveAsync(patient, c.Room, c.Exam, "Khám " + c.Dx.ToLower(), c.Card);
            await VitalsAsync(id, temperature: c.Icd.StartsWith('J') ? 38.1m : 36.8m, systolic: c.Icd == "I10" ? 158 : 118, weight: c.Age < 16 ? 26 : 61);
            await ExamineAsync(id, "bsnoi", c.Icd, c.Dx, "Tỉnh, tiếp xúc tốt. Tim phổi chưa ghi nhận bất thường khác.");
            if (c.Labs.Length > 0)
            {
                await OrderAsync(id, "bsnoi", c.Labs);
                if (c.Card == null) await PrepayAsync(id);
                await ResultsAsync(id, abnormal: c.Abnormal);
            }
            await PrescribeAsync(id, "bsnoi", false, c.Rx);
            await FinishAsync(id, "bsnoi");
            await SettleAsync(id, (PaymentMethod)(i % 3 + 1));
            // Một đơn để lại chờ cấp phát cho quầy dược
            if (c.Name != "Phan Văn Sơn") await DispenseAsync(id);
            await BackdateAsync(id, c.Card == null ? c.Days : ThisMonth(c.Days));
            if (i % 2 == 0) await SignAsync(id, "bsnoi");
            await ConsentAsync(patient.PatientId);
            i++;
        }

        // Cảnh báo tương tác thuốc được bác sĩ xác nhận bỏ qua; chưa quyết toán (chờ ở quầy thu ngân)
        var tim = await NewPatientAsync("Cao Văn Bền", 71, Gender.Male);
        var enc = await ReceiveAsync(tim, "PK01", "02.1896", "Đau tức ngực, đau dạ dày", "HT3");
        await VitalsAsync(enc, pulse: 88, systolic: 142, diastolic: 86);
        await ExamineAsync(enc, "bsnoi", "I25.1", "Bệnh tim thiếu máu cục bộ, viêm dạ dày", "Tim đều, không tiếng thổi.", "K29.7");
        await PrescribeAsync(enc, "bsnoi", true, ("40.66", 30m, "Ngày 1 viên"), ("40.677", 30m, "Ngày 1 viên trước ăn"));
        await FinishAsync(enc, "bsnoi");
    }

    // ------------------------------------------------------------ THỦ THUẬT (cấp cứu) VÀ PHẪU THUẬT ĐÃ LÊN LỊCH
    private async Task SurgeryAsync()
    {
        var patient = await NewPatientAsync("Vũ Đình Khang", 29, Gender.Male);
        var id = await ReceiveAsync(patient, "PKCC", "01.1895", "Vết thương cẳng tay do tai nạn sinh hoạt", "DN4", emergency: true);
        await VitalsAsync(id, pulse: 96, weight: 66);
        await ExamineAsync(id, "bsngoai", "S61.9", "Vết thương phần mềm cổ tay", "Vết thương 6 cm, bờ gọn, vận động ngón tay bình thường.");
        await OrderAsync(id, "bsngoai", "10.9001.0075");
        As("bsngoai");
        var item = await _db.OrderItems.FirstAsync(x => x.ServiceOrder!.EncounterId == id && x.ServiceItem!.Group == ServiceGroup.Procedure);
        var surgery = await S<SurgeryService>().ScheduleAsync(item.Id, _rooms["PTT01"].Id, DateTime.Now, 30, "Gây tê tại chỗ", "Vết thương cổ tay",
            new[] { new SurgeryMemberInput(_users["bsngoai"].Id, SurgeryRole.Surgeon), new SurgeryMemberInput(_users["dieuduong"].Id, SurgeryRole.CirculatingNurse) });
        As("bsngoai");
        await S<SurgeryService>().StartAsync(surgery.Id);
        As("bsngoai");
        await S<SurgeryService>().CompleteAsync(surgery.Id, "Vết thương phần mềm cổ tay đã khâu", "Rửa sạch, cắt lọc, khâu 6 mũi, băng vô khuẩn.", null, "Gây tê tại chỗ");
        As("dieuduong");
        await S<SupplyService>().UseAsync(await Enc(id), _warehouses["KHO-NGT"].Id,
            new[] { new QtyLineInput(_drugs["VT.001"].Id, 2), new QtyLineInput(_drugs["VT.003"].Id, 2), new QtyLineInput(_drugs["VT.004"].Id, 5) });
        await PrescribeAsync(id, "bsngoai", false, ("40.48", 15m, "Ngày 3 lần, mỗi lần 1 viên"), ("40.1", 10m, "Uống 1 viên khi đau"));
        await FinishAsync(id, "bsngoai");
        await SettleAsync(id);
        await DispenseAsync(id);
        await BackdateAsync(id, Math.Min(5, DateTime.Today.Day - 1));
        await SignAsync(id, "bsngoai");

        // Nội trú ngoại khoa chờ mổ ngày mai
        var choMo = await NewPatientAsync("Nguyễn Thị Tuyết", 44, Gender.Female);
        var enc = await ReceiveAsync(choMo, "PK03", "10.1900", "Đau hạ sườn phải tái diễn", "DN4");
        await VitalsAsync(enc);
        await ExamineAsync(enc, "bsngoai", "K80.2", "Sỏi túi mật", "Ấn đau nhẹ hạ sườn phải.");
        await OrderAsync(enc, "bsngoai", "18.0001.0001", "22.0120.1370");
        await ResultsAsync(enc, conclusion: "Sỏi túi mật 12 mm.");
        await AdmitAsync(enc, "bsngoai", "K19", "Phẫu thuật theo chương trình");
        await BedAsync(enc, "B-NGO1-01");
        await OrderAsync(enc, "bsngoai", "10.9002.0200");
        As("bsngoai");
        var scheduled = await _db.OrderItems.FirstAsync(x => x.ServiceOrder!.EncounterId == enc && x.ServiceItem!.Group == ServiceGroup.Procedure);
        await S<SurgeryService>().ScheduleAsync(scheduled.Id, _rooms["PM01"].Id, DateTime.Today.AddDays(1).AddHours(8), 60, "Mê nội khí quản", "Sỏi túi mật",
            new[] { new SurgeryMemberInput(_users["bsngoai"].Id, SurgeryRole.Surgeon), new SurgeryMemberInput(_users["bsnoitru"].Id, SurgeryRole.Anesthetist),
                    new SurgeryMemberInput(_users["dieuduong"].Id, SurgeryRole.ScrubNurse) });
        await NoteAsync(enc, "bsngoai", "Tỉnh, đau nhẹ hạ sườn phải. Chuẩn bị mổ.");
        await ConsentAsync(choMo.PatientId);
    }

    // ------------------------------------------------------------ NỘI TRÚ
    private async Task AdmitAsync(int id, string doctor, string department, string reason)
    {
        As(doctor);
        await S<ClinicalService>().AdmitAsync(await Enc(id), _departments[department].Id, reason);
    }

    private async Task BedAsync(int id, string code)
    {
        As("dieuduong");
        var bed = await _db.Beds.FirstAsync(b => b.Code == code);
        await S<InpatientService>().AssignBedAsync(await Enc(id), bed.Id);
    }

    private async Task NoteAsync(int id, string doctor, string progress)
    {
        As(doctor);
        await S<InpatientService>().AddNoteAsync(await Enc(id), progress, "Tiếp tục y lệnh.", "Chăm sóc cấp 2, theo dõi sinh hiệu.");
    }

    private async Task<Payment> DepositAsync(int id, decimal amount, string? note = null)
    {
        As("thungan");
        return await S<BillingService>().DepositAsync(await Enc(id), amount, PaymentMethod.Cash, note);
    }

    /// <summary>Tiếp đón → khám → nhập Khoa Nội, xếp giường, y lệnh đã cấp phát</summary>
    private async Task<int> InpatientCaseAsync((int No, int PatientId) patient, string bed, string icd, string diagnosis, string? card)
    {
        var id = await ReceiveAsync(patient, "PK01", "02.1896", diagnosis, card);
        await VitalsAsync(id, pulse: 102, temperature: 38.6m, systolic: 135, respiratory: 22, spo2: 95);
        await ExamineAsync(id, "bsnoi", icd, diagnosis, "Mệt, cần theo dõi và điều trị nội trú.");
        await OrderAsync(id, "bsnoi", "22.0120.1370", "23.0039.1472", "18.0119.0028");
        if (card == null) await PrepayAsync(id);
        await ResultsAsync(id, abnormal: new() { ["WBC"] = "14.8", ["NEU"] = "84", ["CRP"] = "68" });
        await AdmitAsync(id, "bsnoi", "K03", "Cần điều trị nội trú");
        await BedAsync(id, bed);
        await NoteAsync(id, "bsnoitru", "Sốt, ho nhiều, phổi có ran ẩm đáy phải.");
        await PrescribeAsync(id, "bsnoitru", false, ("40.88", 2m, "Tiêm tĩnh mạch 1g × 2 lần/ngày"), ("40.900", 1m, "Truyền tĩnh mạch"), ("40.1", 4m, "Uống khi sốt"));
        await DispenseAsync(id);
        As("dieuduong");
        await S<SupplyService>().UseAsync(await Enc(id), _warehouses["KHO-NT"].Id, new[] { new QtyLineInput(_drugs["VT.001"].Id, 4), new QtyLineInput(_drugs["VT.004"].Id, 6) });
        return id;
    }

    private async Task DischargeAsync(int id)
    {
        await NoteAsync(id, "bsnoitru", "Hết sốt, ăn uống được, phổi hết ran.");
        As("bsnoitru");
        await S<InpatientService>().DischargeAsync(await Enc(id), TreatmentResult.Improved, DischargeType.Normal, null,
            "Kháng sinh, điều trị triệu chứng", "Ổn định", "Viêm phổi đã ổn định.", "Tái khám sau 7 ngày.");
    }

    private async Task InpatientAsync()
    {
        // 1. Đã ra viện, quyết toán có hoàn tạm ứng, đã ký
        var daRaVien = await NewPatientAsync("Trần Văn Lâm", 63, Gender.Male);
        var id = await InpatientCaseAsync(daRaVien, "B-NOI1-01", "J18.9", "Viêm phổi", "HT3");
        await DepositAsync(id, 3_000_000);
        await BackdateAsync(id, Math.Min(5, DateTime.Today.Day - 1), spread: false);
        await DischargeAsync(id);
        await SettleAsync(id);
        await SignAsync(id, "bsnoitru");
        await ConsentAsync(daRaVien.PatientId);

        // 2. Đã ra viện, chưa quyết toán
        var choThanhToan = await NewPatientAsync("Đặng Thị Cúc", 55, Gender.Female);
        id = await InpatientCaseAsync(choThanhToan, "B-NOI1-02", "J18.9", "Viêm phổi", "DN4");
        await DepositAsync(id, 1_000_000);
        await BackdateAsync(id, 4, spread: false);
        await DischargeAsync(id);

        // 3. Đang nằm viện, có một phiếu tạm ứng bị hủy
        var dangNam = await NewPatientAsync("Huỳnh Văn Tám", 74, Gender.Male);
        id = await InpatientCaseAsync(dangNam, "B-NOI1-03", "J44.9", "Đợt cấp bệnh phổi tắc nghẽn mạn tính", "HT3");
        var wrong = await DepositAsync(id, 5_000_000);
        As("thungan");
        await S<BillingService>().CancelPaymentAsync(await _db.Payments.FirstAsync(p => p.Id == wrong.Id), "Nhập nhầm số tiền");
        await DepositAsync(id, 2_000_000);
        await BackdateAsync(id, 3, spread: false);
        await VitalsAsync(id, pulse: 112, temperature: 38.4m, systolic: 96, diastolic: 60, respiratory: 26, spo2: 91);
        // Bác sĩ khoa khác truy cập khẩn cấp
        var surgeon = As("bsngoai");
        await S<EncounterAccessService>().GrantEmergencyAsync(surgeon.Id, id, "Hội chẩn ngoại khoa vì đau bụng cấp");

        // 4. Vào Cấp cứu rồi chuyển Khoa Nội
        var chuyenKhoa = await NewPatientAsync("Lâm Thị Bích", 68, Gender.Female, "Hoa");
        var enc = await ReceiveAsync(chuyenKhoa, "PKCC", "01.1895", "Chóng mặt, huyết áp cao", "HT3", emergency: true);
        await VitalsAsync(enc, pulse: 94, systolic: 182, diastolic: 104);
        await ExamineAsync(enc, "bsnoi", "I11.9", "Cơn tăng huyết áp", "Tỉnh, không dấu thần kinh khu trú.");
        await AdmitAsync(enc, "bsnoi", "K02", "Theo dõi tại cấp cứu");
        await BedAsync(enc, "B-CC1-01");
        await NoteAsync(enc, "bsnoitru", "Huyết áp giảm dần sau dùng thuốc.");
        As("bsnoitru");
        await S<InpatientService>().TransferDepartmentAsync(await Enc(enc), _departments["K03"].Id, "Ổn định, chuyển khoa điều trị tiếp");
        await BedAsync(enc, "B-NOI2-01");
        await DepositAsync(enc, 1_000_000);
        await BackdateAsync(enc, 1, spread: false);
    }

    // ------------------------------------------------------------ BHYT: lô XML và hồ sơ còn chờ lập lô
    private async Task BhytBatchAsync()
    {
        As("giamdinh");
        await S<BhytXmlService>().CreateBatchAsync(DateTime.Today.Year, DateTime.Today.Month);

        foreach (var (name, age, card) in new[] { ("Tô Minh Khoa", 37, "DN4"), ("Lò Văn Pản", 46, "HN2") })
        {
            var patient = await NewPatientAsync(name, age, Gender.Male, card == "HN2" ? "Thái" : "Kinh");
            var id = await ReceiveAsync(patient, "PK02", "02.1896", "Đau thắt lưng", card);
            await ExamineAsync(id, "bsnoi", "M54.5", "Đau thắt lưng", "Ấn đau cạnh cột sống thắt lưng.");
            await OrderAsync(id, "bsnoi", "18.0074.0028");
            await ResultsAsync(id);
            await PrescribeAsync(id, "bsnoi", false, ("40.1", 15m, "Ngày 3 lần, mỗi lần 1 viên"));
            await FinishAsync(id, "bsnoi");
            await SettleAsync(id);
            await DispenseAsync(id);
            await BackdateAsync(id, 0);
        }
    }

    // ------------------------------------------------------------ HÔM NAY: đang chờ, đang khám, chờ kết quả, lịch hẹn
    private async Task TodayAsync()
    {
        // Đang khám, chờ cận lâm sàng
        var a = await NewPatientAsync("Ngô Gia Hân", 39, Gender.Female);
        var id = await ReceiveAsync(a, "PK01", "02.1896", "Sốt cao ngày thứ 3", "DN4");
        await VitalsAsync(id, pulse: 108, temperature: 39.2m);
        await ExamineAsync(id, "bsnoi", "R50.9", "Sốt chưa rõ nguyên nhân, theo dõi sốt xuất huyết", "Da sung huyết, chưa xuất huyết.");
        await OrderAsync(id, "bsnoi", "24.0164.1622", "22.0120.1370");

        // Có kết quả chờ duyệt
        var b = await NewPatientAsync("Châu Ngọc Ẩn", 60, Gender.Male);
        id = await ReceiveAsync(b, "PK01", "02.1896", "Khát nước, tiểu nhiều", "HT3");
        await ExamineAsync(id, "bsnoi", "E11", "Theo dõi đái tháo đường", "Thể trạng trung bình.");
        await OrderAsync(id, "bsnoi", "23.0075.1494", "23.0051.1494");
        await ResultsAsync(id, approve: false, abnormal: new() { ["GLU"] = "14.2", ["CRE"] = "168" });

        // Thu phí: đã chỉ định, chưa đóng tiền
        var c = await NewPatientAsync("Kiều Thanh Trúc", 26, Gender.Female);
        id = await ReceiveAsync(c, "PK02", "02.1896", "Đau bụng");
        await ExamineAsync(id, "bsnoi", "R10.4", "Đau bụng chưa rõ nguyên nhân", "Bụng mềm.");
        await OrderAsync(id, "bsnoi", "18.0001.0001", "23.0206.1596");

        // Lịch hẹn: một người đã đến, các lịch sắp tới, một lịch bị hủy
        var d = await NewPatientAsync("Quách Văn Đông", 50, Gender.Male);
        As("tiepdon");
        var appointment = await S<AppointmentService>().BookAsync(d.PatientId, null, null, _rooms["PK01"].Id, DateTime.Now.AddMinutes(5), "Tái khám huyết áp");
        var arrived = await ReceiveAsync(d, "PK01", "02.1896", "Tái khám huyết áp", "DN4");
        As("tiepdon");
        await S<AppointmentService>().MarkArrivedAsync(appointment.Id, await Enc(arrived));

        var slot = 0;
        foreach (var (name, phone, room, day) in new[] { ("Lương Thị Mỹ", "0900000901", "PK01", 1), ("Tạ Quốc Huy", "0900000902", "PK02", 1),
                     ("Đinh Văn Sang", "0900000903", "PK03", 2), ("Võ Thị Diệu", "0900000904", "PK04", 3), ("Hà Minh Trí", "0900000905", "PK01", 4) })
        {
            As("tiepdon");
            await S<AppointmentService>().BookAsync(null, name, phone, _rooms[room].Id, DateTime.Today.AddDays(day).AddHours(8).AddMinutes(30 * slot++), "Đặt khám qua điện thoại");
        }
        As("tiepdon");
        var cancelled = await S<AppointmentService>().BookAsync(null, "Mạc Văn Hải", "0900000906", _rooms["PK02"].Id, DateTime.Today.AddDays(2).AddHours(14), "Khám tổng quát");
        As("tiepdon");
        await S<AppointmentService>().CancelAsync(cancelled.Id, "Người bệnh báo bận");

        // Đang chờ khám
        var waiting = new List<int>();
        foreach (var (name, age, g, room, exam, reason, card) in new[]
                 {
                     ("Trịnh Văn Quý", 53, Gender.Male, "PK01", "02.1896", "Ho kéo dài", (string?)"DN4"),
                     ("Âu Thị Liên", 72, Gender.Female, "PK01", "02.1896", "Mệt, khó thở khi gắng sức", "HT3"),
                     ("Dương Bảo Nam", 5, Gender.Male, "PK04", "03.1899", "Sốt, ho", "TE1"),
                     ("Lưu Thị Phượng", 33, Gender.Female, "PK02", "02.1896", "Khám sức khỏe", null),
                     ("Chu Văn Đạt", 41, Gender.Male, "PK03", "10.1900", "Đau cổ tay sau ngã", "DN4")
                 })
            waiting.Add(await ReceiveAsync(await NewPatientAsync(name, age, g), room, exam, reason, card));
        await VitalsAsync(waiting[1], pulse: 118, temperature: 37.9m, systolic: 92, diastolic: 58, respiratory: 26, spo2: 90);

        // Gọi số cho phòng khám Nội 1 và Nhi
        foreach (var encounterId in new[] { waiting[0], waiting[2] })
        {
            var caller = As("bsnoi");
            var e = await Enc(encounterId);
            _db.QueueCalls.Add(new QueueCall { RoomId = e.ExamRoomId!.Value, EncounterId = e.Id, CalledAt = DateTime.Now, CalledById = caller.Id });
            await _db.SaveChangesAsync();
        }

        // Lượt tiếp đón bị hủy
        var f = await NewPatientAsync("Vương Thị Nga", 47, Gender.Female);
        id = await ReceiveAsync(f, "PK02", "02.1896", "Đau đầu");
        As("tiepdon");
        await S<ReceptionService>().CancelAsync(await Enc(id), "Người bệnh xin về");
    }
}
