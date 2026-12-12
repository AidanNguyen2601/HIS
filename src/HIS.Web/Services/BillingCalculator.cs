using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Kết quả tính chi phí một hồ sơ</summary>
public class BillTotals
{
    public decimal Total { get; set; }
    public decimal BhytBase { get; set; }
    public decimal InsurancePays { get; set; }
    public decimal CoPay { get; set; }
    public decimal SelfPay { get; set; }
    public decimal AppliedBenefitPct { get; set; }
    public bool LowCostRuleApplied { get; set; }
    public bool CardValid { get; set; }
    public decimal Deposits { get; set; }
    public decimal Prepayments { get; set; }
    public decimal Refunds { get; set; }
    public decimal Settled { get; set; }
    public decimal PatientPays => CoPay + SelfPay;
    /// <summary>Số tiền người bệnh đã nộp (tạm ứng + thu trước + thanh toán − hoàn trả)</summary>
    public decimal Paid => Deposits + Prepayments + Settled - Refunds;
    /// <summary>Dương: còn phải thu; âm: phải hoàn trả</summary>
    public decimal Due => PatientPays - Paid;
}

/// <summary>
/// Tính chi phí KCB theo quy tắc BHYT:
/// - Thành tiền BV = SL × đơn giá; phần BHYT = SL × đơn giá BHYT × tỷ lệ thanh toán (TYLE_TT_BH) nếu dịch vụ/thuốc thuộc danh mục và thẻ còn hạn tại ngày chỉ định.
/// - Mức hưởng = mức theo thẻ; không đúng tuyến nhân thêm tỷ lệ cấu hình (nội trú / ngoại trú).
/// - Đúng tuyến và tổng chi phí BHYT một lần KCB thấp hơn 15% lương cơ sở → BHYT trả 100%.
/// - BHYT trả = phần BHYT × mức hưởng; người bệnh cùng chi trả = phần BHYT − BHYT trả; người bệnh tự trả = thành tiền BV − phần BHYT.
/// </summary>
public static class BillingCalculator
{
    public static BillTotals Compute(Encounter enc, IReadOnlyCollection<Charge> charges, IEnumerable<Payment> payments, HisSettings cfg)
    {
        var t = new BillTotals();
        var active = charges.Where(c => !c.IsCancelled).ToList();
        var bhyt = enc.Category == PatientCategory.Bhyt && !string.IsNullOrEmpty(enc.CardNo);
        t.CardValid = bhyt;

        foreach (var c in active)
        {
            c.Amount = Math.Round(c.Quantity * c.UnitPrice, 0);
            var dateOk = bhyt && (enc.CardFrom == null || c.OrderedAt.Date >= enc.CardFrom.Value.Date) && (enc.CardTo == null || c.OrderedAt.Date <= enc.CardTo.Value.Date);
            c.BhytAmount = dateOk && c.IsBhytCovered ? Math.Min(c.Amount, Math.Round(c.Quantity * c.BhytUnitPrice * c.BhytRatePct / 100, 0)) : 0;
        }
        t.BhytBase = active.Sum(c => c.BhytAmount);

        decimal pct = 0;
        if (bhyt)
        {
            pct = enc.BenefitPct;
            if (!enc.IsRightRoute && !enc.IsEmergency)
                pct = Math.Round(pct * (enc.Type == EncounterType.Inpatient ? cfg.OffRouteInpatientRatePct : cfg.OffRouteOutpatientRatePct) / 100, 2);
            else if (t.BhytBase > 0 && t.BhytBase < cfg.LowCostThreshold)
            {
                pct = 100;
                t.LowCostRuleApplied = true;
            }
        }
        t.AppliedBenefitPct = pct;

        foreach (var c in active)
        {
            c.InsurancePays = Math.Round(c.BhytAmount * pct / 100, 0);
            c.PatientCoPay = c.BhytAmount - c.InsurancePays;
            c.PatientSelfPay = c.Amount - c.BhytAmount;
        }
        foreach (var c in charges.Where(c => c.IsCancelled))
        {
            c.Amount = c.BhytAmount = c.InsurancePays = c.PatientCoPay = c.PatientSelfPay = 0;
        }

        t.Total = active.Sum(c => c.Amount);
        t.InsurancePays = active.Sum(c => c.InsurancePays);
        t.CoPay = active.Sum(c => c.PatientCoPay);
        t.SelfPay = active.Sum(c => c.PatientSelfPay);

        foreach (var p in payments.Where(p => !p.IsCancelled))
        {
            switch (p.Kind)
            {
                case PaymentKind.Deposit: t.Deposits += p.Amount; break;
                case PaymentKind.Prepayment: t.Prepayments += p.Amount; break;
                case PaymentKind.Settlement: t.Settled += p.Amount; break;
                case PaymentKind.Refund: t.Refunds += p.Amount; break;
            }
        }
        return t;
    }

    /// <summary>Phần người bệnh phải trả cho một số dòng chi phí cụ thể (dùng khi thu trước dịch vụ cho người bệnh thu phí)</summary>
    public static decimal PatientPart(Encounter enc, IEnumerable<Charge> selected) =>
        enc.Category == PatientCategory.Fee ? selected.Where(c => !c.IsCancelled).Sum(c => Math.Round(c.Quantity * c.UnitPrice, 0)) : 0;
}
