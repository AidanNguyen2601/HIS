using static HIS.Web.Infrastructure.Lang;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

public record ClinicalAlert(string Level, string Title, string Detail);

public record News2Result(int Score, string Risk, bool SingleRed);

/// <summary>
/// Hỗ trợ quyết định lâm sàng theo quy tắc cố định. Chỉ cảnh báo, không tự thay đổi y lệnh;
/// người phụ trách chuyên môn của bệnh viện cần duyệt quy tắc và ngưỡng trước khi dùng thật.
/// </summary>
public static class ClinicalDecision
{
    /// <summary>NEWS2 (Royal College of Physicians, 2017), thang SpO2 số 1. Trả null nếu thiếu thông số.</summary>
    public static News2Result? News2(VitalSign v)
    {
        if (v.RespiratoryRate is not { } rr || v.SpO2 is not { } spo2 || v.Systolic is not { } sbp || v.Pulse is not { } hr || v.Temperature is not { } t)
            return null;
        var parts = new[]
        {
            rr <= 8 ? 3 : rr <= 11 ? 1 : rr <= 20 ? 0 : rr <= 24 ? 2 : 3,
            spo2 <= 91 ? 3 : spo2 <= 93 ? 2 : spo2 <= 95 ? 1 : 0,
            sbp <= 90 ? 3 : sbp <= 100 ? 2 : sbp <= 110 ? 1 : sbp <= 219 ? 0 : 3,
            hr <= 40 ? 3 : hr <= 50 ? 1 : hr <= 90 ? 0 : hr <= 110 ? 1 : hr <= 130 ? 2 : 3,
            t <= 35.0m ? 3 : t <= 36.0m ? 1 : t <= 38.0m ? 0 : t <= 39.0m ? 1 : 2,
            v.ReducedConsciousness ? 3 : 0,
        };
        var score = parts.Sum() + (v.OnOxygen ? 2 : 0);
        var red = parts.Contains(3);
        var risk = score >= 7 ? "Cao" : score >= 5 ? "Trung bình" : red ? "Thấp – trung bình (có thông số 3 điểm)" : "Thấp";
        return new News2Result(score, risk, red);
    }

    /// <summary>eGFR theo CKD-EPI 2021 (không dùng hệ số chủng tộc), creatinin µmol/L, người từ 18 tuổi</summary>
    public static int? Egfr(decimal creatinineUmol, int age, Gender gender)
    {
        if (creatinineUmol <= 0 || age < 18) return null;
        var female = gender == Gender.Female;
        var ratio = (double)creatinineUmol / 88.4 / (female ? 0.7 : 0.9);
        var alpha = female ? -0.241 : -0.302;
        var value = 142 * Math.Pow(Math.Min(ratio, 1), alpha) * Math.Pow(Math.Max(ratio, 1), -1.200) * Math.Pow(0.9938, age) * (female ? 1.012 : 1);
        return (int)Math.Round(value);
    }

    private record PopulationRule(string[] Ingredients, string Level, string Message, Func<int, bool, bool> Applies);

    private static bool Pregnant(int age, bool pregnant) => pregnant;

    // Danh sách tối thiểu cho các nhóm nguy cơ hay gặp; dược lâm sàng của bệnh viện cần duyệt và bổ sung
    private static readonly PopulationRule[] PopulationRules =
    {
        new(new[] { "warfarin", "acenocoumarol", "isotretinoin", "methotrexat", "misoprostol", "valpro" }, "danger", "Chống chỉ định hoặc rất nguy hại cho thai.", Pregnant),
        new(new[] { "enalapril", "captopril", "perindopril", "lisinopril", "losartan", "valsartan", "telmisartan", "irbesartan" }, "danger", "Thuốc ức chế men chuyển / chẹn thụ thể angiotensin: chống chỉ định khi mang thai.", Pregnant),
        new(new[] { "atorvastatin", "simvastatin", "rosuvastatin", "doxycyclin", "tetracyclin", "ciprofloxacin", "levofloxacin" }, "danger", "Không dùng cho phụ nữ mang thai.", Pregnant),
        new(new[] { "ibuprofen", "diclofenac", "meloxicam", "naproxen" }, "warning", "Thuốc kháng viêm không steroid: tránh dùng khi mang thai, nhất là 3 tháng cuối.", Pregnant),
        new(new[] { "acetylsalicylic", "aspirin" }, "danger", "Trẻ dưới 16 tuổi: nguy cơ hội chứng Reye.", (age, _) => age < 16),
        new(new[] { "tetracyclin", "doxycyclin" }, "warning", "Trẻ dưới 8 tuổi: ảnh hưởng men răng và xương.", (age, _) => age < 8),
        new(new[] { "ciprofloxacin", "levofloxacin", "moxifloxacin", "ofloxacin" }, "warning", "Người dưới 18 tuổi: chỉ dùng fluoroquinolon khi không có lựa chọn khác.", (age, _) => age < 18),
        new(new[] { "codein", "tramadol" }, "danger", "Trẻ dưới 12 tuổi: nguy cơ suy hô hấp.", (age, _) => age < 12),
        new(new[] { "diazepam", "amitriptylin", "clorpheniramin", "chlorpheniramin" }, "warning", "Từ 65 tuổi: tăng nguy cơ lú lẫn, té ngã.", (age, _) => age >= 65),
        new(new[] { "ibuprofen", "diclofenac", "meloxicam", "naproxen" }, "warning", "Từ 65 tuổi: thuốc kháng viêm không steroid tăng nguy cơ xuất huyết tiêu hóa, suy thận.", (age, _) => age >= 65),
        new(new[] { "glibenclamid" }, "warning", "Từ 65 tuổi: nguy cơ hạ đường huyết kéo dài.", (age, _) => age >= 65),
    };

    /// <summary>Cảnh báo thuốc theo đối tượng: thai kỳ, trẻ em, người cao tuổi</summary>
    public static IEnumerable<ClinicalAlert> Population(IEnumerable<Drug> drugs, int age, bool pregnant)
    {
        foreach (var d in drugs)
        {
            var ingredients = d.ActiveIngredient.ToLowerInvariant();
            foreach (var rule in PopulationRules.Where(r => r.Applies(age, pregnant) && r.Ingredients.Any(ingredients.Contains)))
                yield return new ClinicalAlert(rule.Level, L("{0} – đối tượng cần lưu ý", d.Name), L(rule.Message));
        }
    }

    // Ngưỡng báo động theo mã chỉ số, cùng đơn vị với danh mục mẫu (mmol/L, g/L, G/L)
    private static readonly Dictionary<string, (decimal? Low, decimal? High)> CriticalRanges = new()
    {
        ["GLU"] = (2.8m, 22.2m), ["K"] = (2.8m, 6.2m), ["NA"] = (120, 160), ["HGB"] = (70, 200), ["PLT"] = (20, 1000), ["WBC"] = (1, 50)
    };

    /// <summary>Kết quả xét nghiệm vượt ngưỡng báo động, cần báo ngay cho bác sĩ</summary>
    public static bool IsCritical(string parameterCode, string value) =>
        CriticalRanges.TryGetValue(parameterCode.ToUpperInvariant(), out var range)
        && decimal.TryParse(value.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var n)
        && (n < range.Low || n > range.High);

    private record RenalRule(string Ingredient, int Below, string Level, string Message);

    private static readonly RenalRule[] RenalRules =
    {
        new("metformin", 30, "danger", "Chống chỉ định metformin khi eGFR < 30."),
        new("metformin", 45, "warning", "eGFR 30–44: cân nhắc giảm liều metformin, không nên khởi trị."),
        new("ibuprofen", 30, "danger", "Tránh thuốc kháng viêm không steroid khi eGFR < 30."),
        new("gliclazid", 30, "danger", "Chống chỉ định gliclazid khi suy thận nặng (eGFR < 30)."),
    };

    /// <summary>Cảnh báo thuốc theo chức năng thận cho danh sách hoạt chất</summary>
    public static IEnumerable<ClinicalAlert> Renal(IEnumerable<Drug> drugs, int egfr)
    {
        foreach (var d in drugs)
        {
            var ingredients = d.ActiveIngredient.ToLowerInvariant();
            // Mỗi thuốc chỉ lấy ngưỡng nặng nhất đang vi phạm
            foreach (var g in RenalRules.Where(r => ingredients.Contains(r.Ingredient) && egfr < r.Below).GroupBy(r => r.Ingredient))
            {
                var rule = g.OrderBy(r => r.Below).First();
                yield return new ClinicalAlert(rule.Level, L("{0} – chức năng thận", d.Name), L("{0} (eGFR hiện tại {1})", L(rule.Message), egfr));
            }
        }
    }
}
