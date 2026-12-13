using System.Security.Claims;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace HIS.Tests;

/// <summary>Chạy khi có biến HIS_TEST_DB (chuỗi kết nối PostgreSQL có quyền tạo CSDL); xem test-his.ps1</summary>
public sealed class DbFactAttribute : FactAttribute
{
    public DbFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TestDatabase.Variable))) Skip = "Chưa đặt HIS_TEST_DB";
    }
}

public sealed class DbTheoryAttribute : TheoryAttribute
{
    public DbTheoryAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TestDatabase.Variable))) Skip = "Chưa đặt HIS_TEST_DB";
    }
}

/// <summary>Một CSDL riêng cho mỗi lần chạy, tạo bằng migrations + dữ liệu mẫu, xóa khi xong</summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public const string Variable = "HIS_TEST_DB";
    private string _connection = "";

    public HisDbContext Create() => new(new DbContextOptionsBuilder<HisDbContext>().UseNpgsql(_connection).Options);
    public string ConnectionString => _connection;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(server)) return;
        _connection = new NpgsqlConnectionStringBuilder(server) { Database = "his_test_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        var services = new ServiceCollection().AddDbContext<HisDbContext>(o => o.UseNpgsql(_connection)).BuildServiceProvider();
        await DbSeeder.InitializeAsync(services, new ConfigurationBuilder().Build(), NullLogger.Instance);
    }

    public async Task DisposeAsync()
    {
        if (_connection == "") return;
        await using var db = Create();
        await db.Database.EnsureDeletedAsync();
    }
}

public class DatabaseTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public DatabaseTests(TestDatabase database) => _database = database;

    private static CurrentUser Nobody() => new(new HttpContextAccessor());

    private async Task<(int Warehouse, Drug Drug)> NewDrugAsync(params (int DaysToExpiry, decimal Qty)[] lots)
    {
        await using var db = _database.Create();
        var warehouse = await db.Warehouses.FirstAsync(w => w.Type == WarehouseType.Main);
        var drug = new Drug { Code = "T" + Guid.NewGuid().ToString("N")[..12], Name = "Thuốc thử", ActiveIngredient = "thử" };
        db.Drugs.Add(drug);
        var n = 0;
        foreach (var (days, qty) in lots)
            db.DrugLots.Add(new DrugLot { WarehouseId = warehouse.Id, Drug = drug, LotNo = $"L{++n}", ExpiryDate = DateTime.Today.AddDays(days), Quantity = qty, UnitCost = 1 });
        await db.SaveChangesAsync();
        return (warehouse.Id, drug);
    }

    private async Task<Dictionary<string, decimal>> LotsAsync(int drugId)
    {
        await using var db = _database.Create();
        return await db.DrugLots.Where(l => l.DrugId == drugId).ToDictionaryAsync(l => l.LotNo, l => l.Quantity);
    }

    [DbFact]
    public async Task StockIssuesEarliestExpiryAndSkipsExpired()
    {
        var (wh, drug) = await NewDrugAsync((-1, 100), (200, 10), (30, 5));
        await using var db = _database.Create();
        var pharmacy = new PharmacyService(db, Nobody());
        await pharmacy.IssueAsync(wh, StockTxType.Consume, new[] { (drug, 8m) }, null, "thử");
        var lots = await LotsAsync(drug.Id);
        Assert.Equal((100m, 7m, 0m), (lots["L1"], lots["L2"], lots["L3"]));
        await Assert.ThrowsAsync<BusinessException>(() => pharmacy.IssueAsync(wh, StockTxType.Consume, new[] { (drug, 8m) }, null, "quá tồn"));
    }

    [DbFact]
    public async Task TwoUsersCannotTakeTheSameStock()
    {
        var (_, drug) = await NewDrugAsync((100, 10));
        await using var first = _database.Create();
        await using var second = _database.Create();
        var a = await first.DrugLots.SingleAsync(l => l.DrugId == drug.Id);
        var b = await second.DrugLots.SingleAsync(l => l.DrugId == drug.Id);
        a.Quantity -= 8; b.Quantity -= 8;
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal(2m, (await LotsAsync(drug.Id))["L1"]);
    }

    [DbFact]
    public async Task ParallelDocumentNumbersDoNotCollide()
    {
        var (wh, _) = await NewDrugAsync();
        var numbers = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var db = _database.Create();
            await using var tx = await db.Database.BeginTransactionAsync();
            var number = await DocNumbers.NextAsync(db, db.StockTransactions.Select(t => t.Number), "ZZ", DateTime.Now);
            db.StockTransactions.Add(new StockTransaction { Number = number, Date = DateTime.Now, Type = StockTxType.Adjust, WarehouseId = wh });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return number;
        }));
        Assert.Equal(12, numbers.Distinct().Count());
    }

    private static StaffLoginService Login(HisDbContext db) => new(db, Options.Create(new SecuritySettings { MaxFailedLogins = 3, LockMinutes = 15 }));

    [DbFact]
    public async Task AccountLocksAfterRepeatedFailures()
    {
        for (var i = 0; i < 3; i++)
        {
            await using var db = _database.Create();
            Assert.Null(await Login(db).VerifyAsync("duoc", "sai"));
        }
        await using var locked = _database.Create();
        Assert.Null(await Login(locked).VerifyAsync("duoc", DbSeeder.DemoPassword));
        Assert.True((await locked.Users.AsNoTracking().SingleAsync(u => u.Username == "duoc")).LockedUntil > DateTime.Now);
    }

    [DbFact]
    public async Task ParallelWrongPasswordsAreAllCounted()
    {
        await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            await using var db = _database.Create();
            await Login(db).VerifyAsync("cdha", "sai");
        }));
        await using var check = _database.Create();
        Assert.NotNull((await check.Users.SingleAsync(u => u.Username == "cdha")).LockedUntil);
    }

    [DbFact]
    public async Task WrongConfirmationPasswordsLockTheAccountAndEndItsSessions()
    {
        // Mỗi lần thử là một request: một giao dịch riêng được commit, như TransactionFilter
        async Task<PasswordConfirmation> Try(int id, string password)
        {
            await using var db = _database.Create();
            await using var tx = await db.Database.BeginTransactionAsync();
            var (result, _) = await Login(db).ConfirmAsync(id, password);
            await tx.CommitAsync();
            return result;
        }

        await using var read = _database.Create();
        var user = await read.Users.AsNoTracking().SingleAsync(u => u.Username == "thungan");
        Assert.Equal(PasswordConfirmation.Wrong, await Try(user.Id, "sai"));
        Assert.Equal(PasswordConfirmation.Ok, await Try(user.Id, DbSeeder.DemoPassword));   // đúng thì đếm lại từ đầu
        Assert.Equal(PasswordConfirmation.Wrong, await Try(user.Id, "sai"));
        Assert.Equal(PasswordConfirmation.Wrong, await Try(user.Id, "sai"));
        Assert.Equal(PasswordConfirmation.JustLocked, await Try(user.Id, "sai"));
        Assert.Equal(PasswordConfirmation.Locked, await Try(user.Id, DbSeeder.DemoPassword));
        var after = await read.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.NotEqual(user.SecurityStamp, after.SecurityStamp);
        Assert.True(after.LockedUntil > DateTime.Now);
    }

    [DbFact]
    public async Task DoctorsOnlyOpenRecordsOfTheirDepartment()
    {
        await using var db = _database.Create();
        var clinic = await db.Rooms.Include(r => r.Department).FirstAsync(r => r.Type == RoomType.Clinic && r.Department!.Code == "K01");
        var patient = new Patient { Code = "BNTEST01", FullName = "NGƯỜI THỬ", DateOfBirth = new DateTime(1980, 1, 1) };
        var encounter = new Encounter { Number = "TEST0001", Patient = patient, ExamRoomId = clinic.Id, DepartmentId = clinic.DepartmentId };
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        async Task<ClaimsPrincipal> As(string username)
        {
            var u = await db.Users.SingleAsync(x => x.Username == username);
            return new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()), new Claim(ClaimTypes.Role, u.Role),
                new Claim(ClaimsExtensions.DepartmentClaim, u.DepartmentId.ToString()!)
            }, "test"));
        }

        var access = new EncounterAccessService(db, Options.Create(new SecuritySettings()));
        var surgeon = await As("bsngoai");
        Assert.True(await access.CanAccessAsync(await As("bsnoi"), encounter.Id));      // cùng khoa
        Assert.True(await access.CanAccessAsync(await As("admin"), encounter.Id));
        Assert.False(await access.CanAccessAsync(surgeon, encounter.Id));
        await Assert.ThrowsAsync<BusinessException>(() => access.GrantEmergencyAsync(surgeon.GetUserId(), encounter.Id, "gấp"));
        await access.GrantEmergencyAsync(surgeon.GetUserId(), encounter.Id, "Hội chẩn ngoại khoa khẩn");
        Assert.True(await access.CanAccessAsync(surgeon, encounter.Id));
    }
}
