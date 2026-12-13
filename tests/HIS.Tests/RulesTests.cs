using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Xunit;

namespace HIS.Tests;

/// <summary>Quy tắc viện phí – BHYT (không cần CSDL)</summary>
public class BillingCalculatorTests
{
    private static readonly HisSettings Cfg = new() { BaseSalary = 2_530_000, LowCostThresholdPct = 15, OffRouteInpatientRatePct = 100, OffRouteOutpatientRatePct = 0 };

    private static Encounter Bhyt(decimal pct = 80, bool rightRoute = true, bool emergency = false, EncounterType type = EncounterType.Outpatient) => new()
    {
        Category = PatientCategory.Bhyt, CardNo = "DN4797900000001", BenefitPct = pct, IsRightRoute = rightRoute, IsEmergency = emergency, Type = type,
        CardFrom = new DateTime(2026, 1, 1), CardTo = new DateTime(2026, 12, 31)
    };

    private static Charge Item(decimal price, decimal? bhytPrice = null, decimal qty = 1, decimal ratePct = 100, DateTime? at = null) => new()
    {
        Quantity = qty, UnitPrice = price, BhytUnitPrice = bhytPrice ?? price, IsBhytCovered = true, BhytRatePct = ratePct, OrderedAt = at ?? new DateTime(2026, 6, 1)
    };

    private static BillTotals Compute(Encounter e, params Charge[] charges) => BillingCalculator.Compute(e, charges, Array.Empty<Payment>(), Cfg);

    [Fact]
    public void FeePatientPaysEverything()
    {
        var t = Compute(new Encounter { Category = PatientCategory.Fee }, Item(100_000), Item(50_000, qty: 2));
        Assert.Equal((200_000m, 0m, 200_000m), (t.Total, t.InsurancePays, t.PatientPays));
    }

    [Fact]
    public void RightRouteUsesCardBenefit()
    {
        var t = Compute(Bhyt(80), Item(1_000_000));
        Assert.Equal((800_000m, 200_000m, 0m), (t.InsurancePays, t.CoPay, t.SelfPay));
    }

    [Theory]
    [InlineData(379_499, true)]   // dưới 15% lương cơ sở (379.500)
    [InlineData(379_500, false)]
    public void LowCostRule(decimal cost, bool full)
    {
        var t = Compute(Bhyt(80), Item(cost));
        Assert.Equal(full, t.LowCostRuleApplied);
        Assert.Equal(full ? cost : Math.Round(cost * 0.8m, 0), t.InsurancePays);
    }

    [Fact]
    public void PriceAboveBhytPriceIsSelfPaid()
    {
        var t = Compute(Bhyt(80), Item(1_200_000, bhytPrice: 1_000_000));
        Assert.Equal((800_000m, 200_000m, 200_000m), (t.InsurancePays, t.CoPay, t.SelfPay));
    }

    [Fact]
    public void DrugPaymentRate()
    {
        var t = Compute(Bhyt(100), Item(1_000_000, ratePct: 50));
        Assert.Equal((500_000m, 500_000m), (t.InsurancePays, t.SelfPay));
    }

    [Theory]
    [InlineData(EncounterType.Outpatient, false, 0)]
    [InlineData(EncounterType.Inpatient, false, 800_000)]
    [InlineData(EncounterType.Outpatient, true, 800_000)]   // cấp cứu coi như đúng tuyến
    public void OffRoute(EncounterType type, bool emergency, decimal insurance)
    {
        var t = Compute(Bhyt(80, rightRoute: false, emergency: emergency, type: type), Item(1_000_000));
        Assert.Equal(insurance, t.InsurancePays);
    }

    [Fact]
    public void ServiceOutsideCardValidityIsNotCovered()
    {
        var t = Compute(Bhyt(80), Item(1_000_000, at: new DateTime(2027, 1, 2)));
        Assert.Equal((0m, 1_000_000m), (t.InsurancePays, t.SelfPay));
    }

    [Fact]
    public void CancelledChargesAndPaymentsAreIgnored()
    {
        var cancelled = Item(900_000); cancelled.IsCancelled = true;
        var payments = new[]
        {
            new Payment { Kind = PaymentKind.Deposit, Amount = 300_000 },
            new Payment { Kind = PaymentKind.Refund, Amount = 50_000 },
            new Payment { Kind = PaymentKind.Settlement, Amount = 999_000, IsCancelled = true },
        };
        var t = BillingCalculator.Compute(new Encounter { Category = PatientCategory.Fee }, new[] { Item(100_000), cancelled }, payments, Cfg);
        Assert.Equal((100_000m, 250_000m, -150_000m), (t.Total, t.Paid, t.Due));
    }

    [Theory]
    [InlineData("DN4797900000001", true)]
    [InlineData("DN6797900000001", false)]
    [InlineData("DN479790000001", false)]
    [InlineData("dn4797900000001", false)]
    public void CardFormat(string card, bool valid) => Assert.Equal(valid, BhytCard.IsValidFormat(card));
}

public class ClinicalAndSecurityRulesTests
{
    [Fact]
    public void News2NormalAndSevere()
    {
        var normal = new VitalSign { RespiratoryRate = 16, SpO2 = 98, Systolic = 120, Pulse = 70, Temperature = 37 };
        var severe = new VitalSign { RespiratoryRate = 25, SpO2 = 90, Systolic = 88, Pulse = 135, Temperature = 39.5m, OnOxygen = true };
        Assert.Equal(0, ClinicalDecision.News2(normal)!.Score);
        Assert.Equal(16, ClinicalDecision.News2(severe)!.Score);
        Assert.Null(ClinicalDecision.News2(new VitalSign { Pulse = 70 }));
    }

    [Fact]
    public void Egfr()
    {
        Assert.Equal(14, ClinicalDecision.Egfr(400, 66, Gender.Male));
        Assert.Null(ClinicalDecision.Egfr(80, 17, Gender.Male));
    }

    [Theory]
    [InlineData("Abc@123", false)]          // mật khẩu mẫu / quá ngắn
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("bsnoi2026x", false)]       // chứa tên đăng nhập
    [InlineData("Kham-benh-2026", true)]
    public void PasswordRules(string password, bool ok) => Assert.Equal(ok, PasswordPolicy.Check(password, "bsnoi") == null);

    [Theory]
    [InlineData(0, "Không đồng.")]
    [InlineData(1_005_000, "Một triệu không trăm lẻ năm nghìn đồng.")]
    public void AmountInWords(decimal amount, string words) => Assert.Equal(words, VietnameseNumber.ToWords(amount));
}
