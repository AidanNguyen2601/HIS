using System.Security.Claims;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace HIS.Tests;

public class Wave4RulesTests
{
    [Theory]
    [InlineData(BloodComponent.RedCells, "O-", "AB+", true)]
    [InlineData(BloodComponent.RedCells, "A+", "O+", false)]
    [InlineData(BloodComponent.RedCells, "O+", "O-", false)]
    [InlineData(BloodComponent.Plasma, "AB+", "O-", true)]
    [InlineData(BloodComponent.Plasma, "O+", "A+", false)]
    [InlineData(BloodComponent.Platelets, "A+", "A-", false)]
    [InlineData(BloodComponent.Whole, "O+", "A+", false)]
    [InlineData(BloodComponent.Whole, "A-", "A+", true)]
    public void Blood_compatibility(BloodComponent component, string donor, string recipient, bool expected) =>
        Assert.Equal(expected, BloodRules.Compatible(component, BloodRules.Parse(donor)!.Value, BloodRules.Parse(recipient)!.Value));

    [Theory]
    [InlineData("K", "6,5", true)]
    [InlineData("K", "4.0", false)]
    [InlineData("GLU", "2.0", true)]
    [InlineData("HGB", "65", true)]
    [InlineData("CRE", "900", false)]
    [InlineData("K", "Âm tính", false)]
    public void Critical_lab_values(string code, string value, bool expected) => Assert.Equal(expected, ClinicalDecision.IsCritical(code, value));

    [Fact]
    public void Population_alerts_depend_on_age_and_pregnancy()
    {
        var losartan = new Drug { Name = "Losartan", ActiveIngredient = "Losartan" };
        var aspirin = new Drug { Name = "Aspirin", ActiveIngredient = "Acid acetylsalicylic" };
        Assert.Empty(ClinicalDecision.Population(new[] { losartan, aspirin }, 40, false));
        Assert.Equal("danger", Assert.Single(ClinicalDecision.Population(new[] { losartan }, 30, true)).Level);
        Assert.Single(ClinicalDecision.Population(new[] { aspirin }, 10, false));
    }
}

public class Wave4DatabaseTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public Wave4DatabaseTests(TestDatabase database) => _database = database;

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];
    private sealed class Accessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }

    private async Task<CurrentUser> UserAsync(string username)
    {
        await using var db = _database.Create();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Username == username);
        return new CurrentUser(new Accessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role) }, "test"))
            }
        });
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

    private async Task<Encounter> EncounterAsync()
    {
        await using var db = _database.Create();
        var room = await db.Rooms.FirstAsync(r => r.Type == RoomType.Clinic);
        var encounter = new Encounter
        {
            Number = "T" + Unique(), ExamRoomId = room.Id, DepartmentId = room.DepartmentId, Status = EncounterStatus.Admitted,
            Patient = new Patient { Code = "BN" + Unique(), FullName = "NGƯỜI THỬ", DateOfBirth = new DateTime(1980, 1, 1) }
        };
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();
        return encounter;
    }

    [DbFact]
    public async Task A_vaccine_dose_is_given_once_after_screening_and_reminds_the_next_one()
    {
        var nurse = await UserAsync("dieuduong");
        var patientId = (await EncounterAsync()).PatientId;
        VaccinationService Service(HisDbContext db) => new(db, new AuditService(db, nurse), nurse);
        ScreeningInput Input(int dose, DateTime expiry) => new("Viêm gan B", dose, "L1", expiry, "Không sốt", true);

        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(db => Service(db).ScreenAsync(patientId, Input(1, DateTime.Today.AddDays(-1)))));
        var row = await InTransaction(db => Service(db).ScreenAsync(patientId, Input(1, DateTime.Today.AddDays(90))));
        await Assert.ThrowsAsync<BusinessException>(() => InTransaction(db => Service(db).ScreenAsync(patientId, Input(1, DateTime.Today.AddDays(90)))));
        await InTransaction(async db => { await Service(db).GiveAsync(await db.Vaccinations.SingleAsync(v => v.Id == row.Id), "Cơ delta trái", DateTime.Today.AddDays(7)); return 0; });

        await using var check = _database.Create();
        Assert.Contains(await Service(check).DueAsync(DateTime.Today), v => v.Id == row.Id);
    }

    [DbFact]
    public async Task Blood_is_only_issued_when_compatible_and_checked_by_a_second_person()
    {
        var nurse = await UserAsync("dieuduong");
        var doctor = await UserAsync("bsnoi");
        BloodService Service(HisDbContext db) => new(db, new AuditService(db, nurse), nurse);
        var encounter = await EncounterAsync();
        var wrong = await InTransaction(db => Service(db).ReceiveAsync("T" + Unique(), BloodComponent.RedCells, BloodGroup.APos, 250, DateTime.Today.AddDays(20), null));
        var right = await InTransaction(db => Service(db).ReceiveAsync("T" + Unique(), BloodComponent.RedCells, BloodGroup.OPos, 250, DateTime.Today.AddDays(20), null));

        async Task<Transfusion> Issue(int unit, bool compatible) => await InTransaction(async db =>
            await Service(db).IssueAsync(await db.Encounters.Include(e => e.Patient).SingleAsync(e => e.Id == encounter.Id), unit, "Âm tính", compatible));

        await Assert.ThrowsAsync<BusinessException>(() => Issue(right.Id, true));   // chưa có nhóm máu
        await InTransaction(async db => { await Service(db).SetGroupAsync(await db.Patients.SingleAsync(p => p.Id == encounter.PatientId), BloodGroup.OPos); return 0; });
        await Assert.ThrowsAsync<BusinessException>(() => Issue(wrong.Id, true));
        await Assert.ThrowsAsync<BusinessException>(() => Issue(right.Id, false));
        var transfusion = await Issue(right.Id, true);
        await Assert.ThrowsAsync<BusinessException>(() => Issue(right.Id, true));

        async Task Start(int checker) => await InTransaction(async db =>
        {
            await Service(db).StartAsync(await db.Transfusions.SingleAsync(t => t.Id == transfusion.Id), checker);
            return 0;
        });
        await Assert.ThrowsAsync<BusinessException>(() => Start(nurse.Id!.Value));
        await Start(doctor.Id!.Value);
        await InTransaction(async db => { await Service(db).FinishAsync(await db.Transfusions.SingleAsync(t => t.Id == transfusion.Id), null); return 0; });
        await using var check = _database.Create();
        Assert.Equal(BloodUnitStatus.Transfused, (await check.BloodUnits.SingleAsync(u => u.Id == right.Id)).Status);
    }

    [DbFact]
    public async Task A_restricted_antibiotic_is_not_dispensed_before_someone_else_approves_it()
    {
        var doctor = await UserAsync("bsnoi");
        var pharmacist = await UserAsync("duoc");
        var encounter = await EncounterAsync();
        int rxId, requestId;
        await using (var db = _database.Create())
        {
            var warehouse = await db.Warehouses.FirstAsync(w => w.Type == WarehouseType.Inpatient);
            var drug = new Drug { Code = "T" + Unique(), Name = "Kháng sinh thử", ActiveIngredient = "thử", AntibioticTier = AntibioticService.Restricted };
            db.DrugLots.Add(new DrugLot { WarehouseId = warehouse.Id, Drug = drug, LotNo = "L1", ExpiryDate = DateTime.Today.AddDays(100), Quantity = 20, UnitCost = 1 });
            var rx = new Prescription
            {
                Number = "T" + Unique(), EncounterId = encounter.Id, Type = PrescriptionType.Inpatient, WarehouseId = warehouse.Id, DoctorId = doctor.Id,
                Items = { new PrescriptionItem { Drug = drug, Quantity = 2, Dosage = "ngày 2 lần" } }
            };
            var request = new AntibioticRequest { Prescription = rx, Drug = drug, Indication = "viêm phổi", RequestedAt = DateTime.Now };
            db.AntibioticRequests.Add(request);
            await db.SaveChangesAsync();
            (rxId, requestId) = (rx.Id, request.Id);
        }

        Task<StockTransaction> Dispense() => InTransaction(async db =>
            await new PharmacyService(db, pharmacist).DispenseAsync(await db.Prescriptions.Include(p => p.Items).SingleAsync(p => p.Id == rxId)));
        Task<int> Review(CurrentUser who) => InTransaction(async db =>
        {
            await new AntibioticService(db, new AuditService(db, who), who).ReviewAsync(requestId, true, null);
            return 0;
        });

        await Assert.ThrowsAsync<BusinessException>(Dispense);
        await Assert.ThrowsAsync<BusinessException>(() => Review(doctor));   // người kê không tự duyệt
        await Review(pharmacist);
        await Dispense();
    }

    [DbFact]
    public async Task Maintenance_moves_the_due_date_and_overdue_equipment_raises_an_alert()
    {
        var admin = await UserAsync("admin");
        var equipment = new Equipment { Code = "TB" + Unique(), Name = "Máy thử", MaintenanceMonths = 6, NextMaintenance = DateTime.Today.AddDays(-1) };
        await using (var db = _database.Create()) { db.Equipments.Add(equipment); await db.SaveChangesAsync(); }

        await using (var db = _database.Create())
        {
            var alerts = new AlertService(db, Options.Create(new AlertSettings()), new MessageSender());
            await alerts.CheckAsync(DateTime.Now, null);
            Assert.True(await db.SystemEvents.AnyAsync(e => e.Kind == "equipment-due"));
            var row = await db.Equipments.SingleAsync(e => e.Id == equipment.Id);
            await new EquipmentService(db, new AuditService(db, admin), admin).LogAsync(row, EquipmentEventKind.Maintenance, DateTime.Today, null, 0);
        }
        await using var check = _database.Create();
        Assert.Equal(DateTime.Today.AddMonths(6), (await check.Equipments.SingleAsync(e => e.Id == equipment.Id)).NextMaintenance);
        Assert.False(await EquipmentService.Due(check, DateTime.Today, 30).AnyAsync(e => e.Id == equipment.Id));
    }
}
