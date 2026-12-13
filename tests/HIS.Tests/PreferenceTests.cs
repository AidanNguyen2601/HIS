using System.Text.Json;
using HIS.Web.Infrastructure;
using HIS.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HIS.Tests;

public class PreferenceTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public PreferenceTests(TestDatabase database) => _database = database;

    private async Task SaveAsync(int userId, string? key, string? value)
    {
        await using var db = _database.Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        await new PreferenceService(db).SaveAsync(userId, key, value);
        await tx.CommitAsync();
    }

    private async Task<int> UserIdAsync(string username)
    {
        await using var db = _database.Create();
        return await db.Users.Where(u => u.Username == username).Select(u => u.Id).SingleAsync();
    }

    [Fact]
    public async Task Preferences_are_per_user_and_overwritten()
    {
        var me = await UserIdAsync("admin");
        var other = await UserIdAsync("duoc");
        await SaveAsync(me, "favorites", "[\"/Patients\"]");
        await SaveAsync(me, "favorites", "[\"/Exam\"]");
        await SaveAsync(me, "grid:patients", "{\"size\":10}");

        await using var db = _database.Create();
        var service = new PreferenceService(db);
        var mine = JsonDocument.Parse(await service.JsonAsync(me)).RootElement;
        Assert.Equal("/Exam", mine.GetProperty("favorites")[0].GetString());
        Assert.Equal("{}", await service.JsonAsync(other));
        Assert.Equal(10, await service.PageSizeAsync(me, "patients", 30));
        Assert.Equal(30, await service.PageSizeAsync(other, "patients", 30));
    }

    [Theory]
    [InlineData("{\"size\":0}", 200)]
    [InlineData("{\"size\":100000}", 200)]
    [InlineData("{\"size\":-5}", 50)]
    [InlineData("{\"size\":\"10\"}", 50)]
    [InlineData("[1]", 50)]
    public async Task Page_size_stays_within_limits(string value, int expected)
    {
        var me = await UserIdAsync("thungan");
        await SaveAsync(me, "grid:audit", value);
        await using var db = _database.Create();
        Assert.Equal(expected, await new PreferenceService(db).PageSizeAsync(me, "audit", 50));
    }

    [Theory]
    [InlineData("other", "1")]
    [InlineData("grid:../x", "1")]
    [InlineData("favorites", "not json")]
    [InlineData("favorites", null)]
    public async Task Invalid_preferences_are_refused(string key, string? value)
    {
        var me = await UserIdAsync("admin");
        await Assert.ThrowsAsync<BusinessException>(() => SaveAsync(me, key, value));
    }

    [Fact]
    public async Task Stored_text_cannot_close_the_script_tag()
    {
        var me = await UserIdAsync("cdha");
        await SaveAsync(me, "favorites", "[\"</script><script>alert(1)</script>\"]");
        await using var db = _database.Create();
        Assert.DoesNotContain("<", await new PreferenceService(db).JsonAsync(me));
    }
}
