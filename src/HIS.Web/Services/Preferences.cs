using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

public class PreferenceService
{
    public const string Favorites = "favorites";
    public const int MaxPageSize = 200, MaxValueLength = 4000, MaxKeys = 200;
    private static readonly Regex KeyPattern = new(@"^(favorites|grid:[a-z0-9\-]{1,60})$", RegexOptions.Compiled);
    private readonly HisDbContext _db;
    public PreferenceService(HisDbContext db) => _db = db;

    /// <summary>Toàn bộ cài đặt của người dùng thành một đối tượng JSON, nhúng được an toàn vào thẻ script</summary>
    public async Task<string> JsonAsync(int userId)
    {
        var rows = await _db.UserPreferences.Where(p => p.UserId == userId).Select(p => new { p.Key, p.Value }).ToListAsync();
        // Bộ mã hóa mặc định đổi < > & thành <… nên giá trị không thoát ra khỏi thẻ được
        return JsonSerializer.Serialize(rows.ToDictionary(r => r.Key, r => JsonSerializer.Deserialize<JsonElement>(r.Value)));
    }

    public async Task SaveAsync(int userId, string? key, string? value)
    {
        if (key == null || !KeyPattern.IsMatch(key)) throw new BusinessException(L("Cài đặt không hợp lệ."));
        if (value == null || value.Length > MaxValueLength || !IsJson(value)) throw new BusinessException(L("Cài đặt không hợp lệ."));
        await _db.LockAsync($"pref:{userId}");
        var row = await _db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId && p.Key == key);
        if (row == null)
        {
            if (await _db.UserPreferences.CountAsync(p => p.UserId == userId) >= MaxKeys) throw new BusinessException(L("Cài đặt không hợp lệ."));
            _db.UserPreferences.Add(row = new UserPreference { UserId = userId, Key = key });
        }
        row.Value = value;
        await _db.SaveChangesAsync();
    }

    /// <summary>Cỡ trang người dùng đã chọn cho lưới phân trang ở máy chủ, trong khoảng 1 – 200</summary>
    public async Task<int> PageSizeAsync(int userId, string grid, int fallback)
    {
        var key = "grid:" + grid;
        var value = await _db.UserPreferences.Where(p => p.UserId == userId && p.Key == key).Select(p => p.Value).FirstOrDefaultAsync();
        if (value == null) return fallback;
        var json = JsonSerializer.Deserialize<JsonElement>(value);
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("size", out var size)
            || size.ValueKind != JsonValueKind.Number || !size.TryGetInt32(out var n) || n < 0) return fallback;
        return n == 0 ? MaxPageSize : Math.Min(n, MaxPageSize);
    }

    private static bool IsJson(string value)
    {
        try { using var _ = JsonDocument.Parse(value); return true; }
        catch (JsonException) { return false; }
    }
}
