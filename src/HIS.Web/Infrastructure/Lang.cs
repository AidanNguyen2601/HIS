using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;

namespace HIS.Web.Infrastructure;

/// <summary>
/// Đa ngôn ngữ giao diện: chuỗi tiếng Việt trong mã là khóa, bản tiếng Anh nằm ở Localization/en.json.
/// Thiếu bản dịch thì hiện tiếng Việt. Chỉ đổi ngôn ngữ giao diện (UICulture), định dạng số và ngày giữ nguyên.
/// Dữ liệu lưu xuống CSDL (nhật ký, lịch sử sửa, XML) phải giữ tiếng Việt: không gọi <see cref="L"/> ở đó.
/// </summary>
public static class Lang
{
    public const string CookieName = "HIS.Lang";
    public static readonly string[] Codes = { "vi", "en" };

    private static readonly IReadOnlyDictionary<string, string> English = Load();

    public static string Code => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? "en" : "vi";

    public static string L(string vi) => Code == "en" && English.TryGetValue(vi, out var en) ? en : vi;

    public static string L(string vi, params object?[] args) => string.Format(CultureInfo.CurrentCulture, L(vi), args);

    /// <summary>Biểu mẫu in là chứng từ chính thức: luôn in tiếng Việt dù người dùng đang xem giao diện tiếng Anh</summary>
    public static void UseVietnamese() => CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");

    private static IReadOnlyDictionary<string, string> Load()
    {
        using var stream = typeof(Lang).Assembly.GetManifestResourceStream("HIS.Web.Localization.en.json");
        return stream == null ? new Dictionary<string, string>() : JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}

/// <summary>Cho DataAnnotations (nhãn trường, thông báo kiểm tra dữ liệu, danh sách enum) dùng chung từ điển</summary>
public class LangStringLocalizerFactory : IStringLocalizerFactory, IStringLocalizer
{
    public IStringLocalizer Create(Type resourceSource) => this;
    public IStringLocalizer Create(string baseName, string location) => this;
    public LocalizedString this[string name] => new(name, Lang.L(name));
    public LocalizedString this[string name, params object[] arguments] => new(name, Lang.L(name, arguments));
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => Array.Empty<LocalizedString>();
}
