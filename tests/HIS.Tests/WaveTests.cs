using System.IO.Compression;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace HIS.Tests;

public class WaveRulesTests
{
    /// <summary>Véc-tơ thử của RFC 6238 (SHA-1), lấy 6 số cuối</summary>
    [Fact]
    public void Totp_matches_the_RFC_vectors_and_rejects_reused_codes()
    {
        var key = Encoding.ASCII.GetBytes("12345678901234567890");
        var at = DateTime.UnixEpoch.AddSeconds(59);
        Assert.Equal("287082", Totp.Code(key, Totp.Step(at)));
        Assert.Equal("081804", Totp.Code(key, Totp.Step(DateTime.UnixEpoch.AddSeconds(1111111109))));
        var secret = Totp.ToBase32(key);
        Assert.Equal(key, Totp.FromBase32(secret));
        var step = Totp.Verify(secret, "287082", 0, at);
        Assert.Equal(1L, step);
        Assert.Null(Totp.Verify(secret, "287082", step!.Value, at));
        Assert.Null(Totp.Verify(secret, "287082", 0, at.AddMinutes(5)));
    }

    [Fact]
    public void Chip_card_QR_is_parsed()
    {
        var card = CccdQr.Parse("001099012345|123456789|Nguyễn Văn An|05031990|Nam|Số 1, Hà Nội|01012022");
        Assert.NotNull(card);
        Assert.Equal(("001099012345", "NGUYỄN VĂN AN", new DateTime(1990, 3, 5), Gender.Male), (card.IdentityNo, card.FullName, card.DateOfBirth, card.Gender));
        Assert.Null(CccdQr.Parse("123|x"));
        Assert.Null(CccdQr.Parse(null));
    }

    [Fact]
    public void Csv_with_semicolons_and_quotes_is_read()
    {
        var rows = SheetReader.Csv("﻿code;name\r\nA1;\"Thuốc \"\"A\"\"; loại 1\"\r\n\r\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "code", "name" }, rows[0]);
        Assert.Equal("Thuốc \"A\"; loại 1", rows[1][1]);
    }

    [Fact]
    public void Xlsx_keeps_cells_in_their_columns()
    {
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string xml) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(xml); }
            const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Add("xl/sharedStrings.xml", $"<sst xmlns=\"{ns}\"><si><t>code</t></si></sst>");
            Add("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{ns}\"><sheetData><row><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"C1\" t=\"inlineStr\"><is><t>x</t></is></c></row></sheetData></worksheet>");
        }
        file.Position = 0;
        Assert.Equal(new[] { "code", "", "x" }, Assert.Single(SheetReader.Read(file, "a.xlsx")));
    }

    [Fact]
    public void Signing_detects_any_change_to_text_or_XML()
    {
        var path = Path.Combine(Path.GetTempPath(), $"his_test_{Guid.NewGuid():N}.pfx");
        using (var rsa = RSA.Create(2048))
        {
            var request = new CertificateRequest("CN=Benh vien thu", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
            File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, "mat-khau-thu"));
        }
        try
        {
            var signing = new SigningService(Options.Create(new SigningSettings { PfxPath = path, PfxPassword = "mat-khau-thu" }));
            var (signature, certificate, subject) = signing.Sign("nội dung");
            Assert.Contains("Benh vien thu", subject);
            Assert.True(SigningService.Verify("nội dung", signature, certificate));
            Assert.False(SigningService.Verify("nội dung đã sửa", signature, certificate));
            var xml = signing.SignXml("<A><SoTien>100</SoTien></A>", "CHUKYDONVI");
            Assert.True(SigningService.VerifyXml(xml));
            Assert.False(SigningService.VerifyXml(xml.Replace(">100<", ">900<")));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Every_clinical_form_string_has_an_English_translation()
    {
        using var stream = typeof(Lang).Assembly.GetManifestResourceStream("HIS.Web.Localization.en.json")!;
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        var missing = FormCatalog.All
            .SelectMany(f => new[] { f.Title, f.Statement }.Concat(f.Signers?.Split(';') ?? Array.Empty<string>())
                .Concat(f.Fields.SelectMany(x => new[] { x.Label }.Concat(x.Options ?? Array.Empty<string>()))))
            // Số La Mã (Mallampati) giống nhau ở hai ngôn ngữ
            .Where(s => !string.IsNullOrEmpty(s) && s.Any(c => c is not ('I' or 'V')) && !english.ContainsKey(s))
            .Distinct().ToList();
        Assert.True(missing.Count == 0, "Thiếu trong Localization/en.json:\n" + string.Join("\n", missing));
    }
}

public class WaveDatabaseTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public WaveDatabaseTests(TestDatabase database) => _database = database;

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    /// <summary>HttpContextAccessor thật giữ context trong AsyncLocal nên không trả ra khỏi phương thức async được</summary>
    private sealed class Accessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }

    private static CurrentUser As(AppUser user) => new(new Accessor
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role) }, "test"))
        }
    });

    private async Task<CurrentUser> UserAsync(string username)
    {
        await using var db = _database.Create();
        return As(await db.Users.AsNoTracking().SingleAsync(u => u.Username == username));
    }

    /// <summary>Chạy như một request: trong một giao dịch</summary>
    private async Task<T> InTransaction<T>(Func<HisDbContext, Task<T>> work)
    {
        await using var db = _database.Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        var result = await work(db);
        await tx.CommitAsync();
        return result;
    }

    private async Task<(int PatientId, string Code, int EncounterId)> AdmittedAsync(EncounterStatus status = EncounterStatus.Admitted)
    {
        await using var db = _database.Create();
        var room = await db.Rooms.FirstAsync(r => r.Type == RoomType.Clinic);
        var patient = new Patient { Code = "BN" + Unique(), FullName = "NGƯỜI THỬ", DateOfBirth = new DateTime(1980, 1, 1) };
        var encounter = new Encounter { Number = "T" + Unique(), Patient = patient, ExamRoomId = room.Id, DepartmentId = room.DepartmentId, Status = status };
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();
        return (patient.Id, patient.Code, encounter.Id);
    }

    [DbFact]
    public async Task Catalogue_import_is_all_or_nothing_and_delays_future_prices()
    {
        var admin = await UserAsync("admin");
        var code = "N" + Unique();
        CatalogImportService Importer(HisDbContext db) => new(db, admin, new AuditService(db, admin));
        var header = "code;name;ingredient;price;effective_date";
        var from = DateTime.Today.AddDays(10);

        var bad = SheetReader.Csv($"{header}\n{code};Thuốc nạp;thử;1000;\nX{code};;thử;abc;");
        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(db => Importer(db).ProcessAsync(CatalogKind.Drug, bad, apply: true)));
        await using (var db = _database.Create()) Assert.False(await db.Drugs.AnyAsync(d => d.Code == code));

        var good = SheetReader.Csv($"{header}\n{code};Thuốc nạp;thử;1000;{from.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)}");
        var preview = await InTransaction(db => Importer(db).ProcessAsync(CatalogKind.Drug, good, apply: false));
        Assert.All(preview.Rows, r => Assert.Null(r.Error));
        var result = await InTransaction(db => Importer(db).ProcessAsync(CatalogKind.Drug, good, apply: true));
        Assert.Equal((1, 0, 0), (result.Added, result.Updated, result.Errors));
        await using var check = _database.Create();
        var drug = await check.Drugs.AsNoTracking().SingleAsync(d => d.Code == code);
        Assert.Equal((0m, false), (drug.Price, drug.IsActive));
        await CatalogImportService.ApplyDuePricesAsync(check, from);
        drug = await check.Drugs.AsNoTracking().SingleAsync(d => d.Code == code);
        Assert.Equal((1000m, true), (drug.Price, drug.IsActive));
    }

    [DbFact]
    public async Task Nurse_cannot_give_more_than_dispensed_or_to_the_wrong_patient()
    {
        var nurse = await UserAsync("admin");
        var (_, patientCode, encounterId) = await AdmittedAsync();
        int itemId;
        await using (var db = _database.Create())
        {
            var drug = new Drug { Code = "M" + Unique(), Name = "Thuốc thử", ActiveIngredient = "thử" };
            var prescription = new Prescription
            {
                Number = "DT" + Unique(), EncounterId = encounterId, Type = PrescriptionType.Inpatient, Status = PrescriptionStatus.Dispensed,
                WarehouseId = (await db.Warehouses.FirstAsync()).Id,
                Items = { new PrescriptionItem { Drug = drug, Quantity = 3 } }
            };
            db.Prescriptions.Add(prescription);
            await db.SaveChangesAsync();
            itemId = prescription.Items.First().Id;
        }
        Task<MedicationAdministration> Give(decimal qty, string code) => InTransaction(db =>
            new MarService(db, nurse, new AuditService(db, nurse)).RecordAsync(encounterId, itemId, qty, AdministrationStatus.Given, code, null));

        await Assert.ThrowsAsync<BusinessException>(() => Give(1, "BN-KHAC"));
        await Give(2, patientCode);
        await Assert.ThrowsAsync<BusinessException>(() => Give(2, patientCode));
        await Give(1, patientCode);
    }

    [DbFact]
    public async Task Department_returns_cannot_exceed_what_was_issued()
    {
        var pharmacist = await UserAsync("duoc");
        int warehouseId, drugId, departmentId;
        await using (var db = _database.Create())
        {
            var warehouse = await db.Warehouses.FirstAsync(w => w.Type == WarehouseType.Main);
            var drug = new Drug { Code = "R" + Unique(), Name = "Thuốc thử", ActiveIngredient = "thử" };
            db.DrugLots.Add(new DrugLot { WarehouseId = warehouse.Id, Drug = drug, LotNo = "L1", ExpiryDate = DateTime.Today.AddDays(90), Quantity = 10, UnitCost = 1 });
            await db.SaveChangesAsync();
            (warehouseId, drugId, departmentId) = (warehouse.Id, drug.Id, (await db.Departments.FirstAsync()).Id);
        }
        RequisitionService Service(HisDbContext db) => new(db, pharmacist, new PharmacyService(db, pharmacist), new AuditService(db, pharmacist));
        var requisition = await InTransaction(db => Service(db).CreateAsync(departmentId, new[] { (drugId, 4m) }, null));
        await InTransaction(async db => { await Service(db).IssueAsync(requisition.Id, warehouseId); return 0; });

        int lineId;
        await using (var db = _database.Create())
            lineId = (await db.StockLines.SingleAsync(l => l.DrugId == drugId && l.StockTransaction!.Type == StockTxType.DepartmentIssue)).Id;
        Task<int> Return(decimal qty) => InTransaction(async db => { await Service(db).ReturnAsync(requisition.Id, new Dictionary<int, decimal> { [lineId] = qty }); return 0; });

        await Assert.ThrowsAsync<BusinessException>(() => Return(5));
        await Return(3);
        await Assert.ThrowsAsync<BusinessException>(() => Return(2));
        await using var check = _database.Create();
        Assert.Equal(9m, (await check.DrugLots.SingleAsync(l => l.DrugId == drugId)).Quantity);
    }

    [DbFact]
    public async Task Merging_moves_every_record_to_the_kept_patient()
    {
        var admin = await UserAsync("admin");
        var (source, _, encounterId) = await AdmittedAsync(EncounterStatus.Settled);
        var (target, _, _) = await AdmittedAsync(EncounterStatus.Settled);
        await using (var db = _database.Create())
        {
            (await db.Patients.FindAsync(source))!.Allergies = "Penicillin";
            await db.SaveChangesAsync();
        }
        await InTransaction(async db => { await new PatientMergeService(db, new AuditService(db, admin)).MergeAsync(source, target, "Trùng CCCD"); return 0; });

        await using var check = _database.Create();
        Assert.Equal(target, (await check.Encounters.SingleAsync(e => e.Id == encounterId)).PatientId);
        Assert.Equal("Penicillin", (await check.Patients.SingleAsync(p => p.Id == target)).Allergies);
        Assert.Equal(target, (await check.Patients.SingleAsync(p => p.Id == source)).MergedIntoId);
        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(async db =>
        {
            await new PatientMergeService(db, new AuditService(db, admin)).MergeAsync(source, target, "lần nữa"); return 0;
        }));
    }

    [DbFact]
    public async Task Closing_a_shift_with_a_difference_needs_a_reason()
    {
        var cashier = await UserAsync("thungan");
        CashShiftService Service(HisDbContext db) => new(db, cashier, new AuditService(db, cashier));
        await InTransaction(db => Service(db).OpenAsync(500_000));
        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(db => Service(db).OpenAsync(0)));
        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(db => Service(db).CloseAsync(400_000, null)));
        var closed = await InTransaction(db => Service(db).CloseAsync(400_000, "Thiếu tiền lẻ"));
        Assert.Equal((500_000m, 400_000m), (closed.ExpectedCash, closed.CountedCash));
    }
}
