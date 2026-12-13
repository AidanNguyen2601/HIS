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
