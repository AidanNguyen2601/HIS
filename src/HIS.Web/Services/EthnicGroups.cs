using System.Globalization;
using System.Text;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>
/// Danh mục các dân tộc Việt Nam (QĐ 121-TCTK/PPCĐ ngày 02/3/1979), dùng cho MA_DANTOC trong XML BHYT.
/// Mã 55 (người nước ngoài) là mã bổ sung theo thông lệ, không nằm trong quyết định trên.
/// </summary>
public static class EthnicGroups
{
    public const string Foreigner = "55";
    /// <summary>Mã quốc tịch Việt Nam (MA_QUOCTICH)</summary>
    public const string Vietnam = "000";

    public static readonly IReadOnlyList<(string Code, string Name)> All = new[]
    {
        ("01", "Kinh"), ("02", "Tày"), ("03", "Thái"), ("04", "Hoa"), ("05", "Khơ-me"), ("06", "Mường"), ("07", "Nùng"), ("08", "HMông"),
        ("09", "Dao"), ("10", "Gia-rai"), ("11", "Ngái"), ("12", "Ê-đê"), ("13", "Ba-na"), ("14", "Xơ-đăng"), ("15", "Sán Chay"), ("16", "Cơ-ho"),
        ("17", "Chăm"), ("18", "Sán Dìu"), ("19", "Hrê"), ("20", "Mnông"), ("21", "Ra-glai"), ("22", "Xtiêng"), ("23", "Bru-Vân Kiều"), ("24", "Thổ"),
        ("25", "Giáy"), ("26", "Cơ-tu"), ("27", "Gié-Triêng"), ("28", "Mạ"), ("29", "Khơ-mú"), ("30", "Co"), ("31", "Tà-ôi"), ("32", "Chơ-ro"),
        ("33", "Kháng"), ("34", "Xinh-mun"), ("35", "Hà Nhì"), ("36", "Chu-ru"), ("37", "Lào"), ("38", "La Chí"), ("39", "La Ha"), ("40", "Phù Lá"),
        ("41", "La Hủ"), ("42", "Lự"), ("43", "Lô Lô"), ("44", "Chứt"), ("45", "Mảng"), ("46", "Pà Thẻn"), ("47", "Cơ Lao"), ("48", "Cống"),
        ("49", "Bố Y"), ("50", "Si La"), ("51", "Pu Péo"), ("52", "Brâu"), ("53", "Ơ Đu"), ("54", "Rơ-măm"), (Foreigner, "Người nước ngoài")
    };

    // Cách viết khác thường gặp trong dữ liệu đã nhập tay (khóa đã bỏ dấu, khoảng trắng, gạch nối)
    private static readonly Dictionary<string, string> ByKey = BuildKeys();

    private static Dictionary<string, string> BuildKeys()
    {
        var map = All.ToDictionary(x => Key(x.Name), x => x.Code);
        foreach (var (alias, code) in new[]
        {
            ("Viet", "01"), ("Khmer", "05"), ("Mông", "08"), ("Mèo", "08"), ("Bahnar", "13"), ("Sedang", "14"),
            ("Koho", "16"), ("Vân Kiều", "23"), ("Bru", "23"), ("Khmu", "29"), ("Cơ Tu", "26"), ("Nước ngoài", Foreigner)
        })
            map[Key(alias)] = code;
        return map;
    }

    private static string Key(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD).ToLowerInvariant())
            if (c == 'đ') sb.Append('d');
            else if (char.IsLetter(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>Mã dân tộc theo tên đã nhập; null nếu không nhận ra</summary>
    public static string? CodeOf(string? name) => ByKey.GetValueOrDefault(Key(name ?? ""));

    /// <summary>Tên đúng theo danh mục; giữ nguyên chuỗi nhập vào nếu không nhận ra; để trống = Kinh</summary>
    public static string Canonical(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return All[0].Name;
        var code = CodeOf(name);
        return code == null ? name.Trim() : All.First(x => x.Code == code).Name;
    }

    /// <summary>Giá trị MA_DANTOC, MA_QUOCTICH của người bệnh; Problem khác null thì chưa được xuất XML</summary>
    public static (string Ethnicity, string Nationality, string? Problem) ForXml(Patient p)
    {
        var nationality = (p.Nationality ?? "").Trim();
        if (nationality.Length != 3 || !nationality.All(char.IsAsciiDigit)) return ("", nationality, "mã quốc tịch phải gồm 3 chữ số");
        // Người nước ngoài không thuộc danh mục dân tộc Việt Nam
        if (nationality != Vietnam) return (Foreigner, nationality, null);
        var code = CodeOf(p.Ethnicity);
        if (code == null) return ("", nationality, $"dân tộc \"{p.Ethnicity}\" không có trong danh mục");
        if (code == Foreigner) return (code, nationality, "người nước ngoài nhưng chưa nhập mã quốc tịch");
        return (code, nationality, null);
    }
}
