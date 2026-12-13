using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Bảng kê chi phí của một hồ sơ (mẫu 01/BV) kèm số liệu tính toán</summary>
public class BillView
{
    public Encounter Encounter { get; set; } = null!;
    public List<Charge> Charges { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public BillTotals Totals { get; set; } = new();
    /// <summary>Dòng chi phí người bệnh thu phí chưa đóng tiền trước (dịch vụ CLS / thuốc ngoại trú)</summary>
    public List<Charge> Unprepaid => Charges.Where(c => !c.IsCancelled && c.PrepaymentId == null && c.ServiceOrderItemId != null).ToList();
}

/// <summary>
/// Viện phí: tạm ứng (nội trú), thu trước dịch vụ (người bệnh thu phí ngoại trú), quyết toán khi kết thúc,
/// hoàn ứng phần thừa, hủy phiếu thu, mở khóa hồ sơ đã thanh toán.
/// </summary>
public class BillingService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    public BillingService(HisDbContext db, CurrentUser me, AuditService audit, IOptions<HisSettings> cfg)
    { _db = db; _me = me; _audit = audit; _cfg = cfg.Value; }

    public async Task<BillView> GetBillAsync(int encounterId)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).Include(e => e.Department).Include(e => e.MainIcd).Include(e => e.Doctor)
            .Include(e => e.SettledBy).FirstOrDefaultAsync(e => e.Id == encounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        var charges = await _db.Charges.Include(c => c.Department).Include(c => c.ServiceItem).Include(c => c.Drug)
            .Where(c => c.EncounterId == encounterId).OrderBy(c => c.XmlGroup).ThenBy(c => c.OrderedAt).ThenBy(c => c.Id).ToListAsync();
        var payments = await _db.Payments.Include(p => p.Cashier).Where(p => p.EncounterId == encounterId).OrderBy(p => p.PaidAt).ToListAsync();
        var view = new BillView { Encounter = enc, Charges = charges, Payments = payments };
        // Hồ sơ đã quyết toán: số liệu từng dòng đã chốt, chỉ tính lại phần tiền đã nộp
        if (enc.Status == EncounterStatus.Settled)
        {
            var t = BillingCalculator.Compute(enc, Array.Empty<Charge>(), payments, _cfg);
            t.Total = enc.TotalCost; t.BhytBase = enc.BhytCost; t.InsurancePays = enc.InsurancePays; t.CoPay = enc.PatientCoPay;
            t.SelfPay = enc.PatientSelfPay; t.AppliedBenefitPct = enc.AppliedBenefitPct; t.CardValid = enc.IsBhyt;
            view.Totals = t;
        }
        else view.Totals = BillingCalculator.Compute(enc, charges, payments, _cfg);
        return view;
    }

    private async Task<Payment> NewPaymentAsync(Encounter enc, PaymentKind kind, PaymentMethod method, decimal amount, string? note)
    {
        var prefix = kind switch { PaymentKind.Deposit => "TU", PaymentKind.Prepayment => "TT", PaymentKind.Settlement => "TT", _ => "HT" };
        var now = DateTime.Now;
        var p = new Payment
        {
            Number = await DocNumbers.NextAsync(_db, _db.Payments.Select(x => x.Number), prefix, now), EncounterId = enc.Id, Kind = kind,
            Method = method, Amount = amount, PaidAt = now, CashierId = _me.Id, Note = note
        };
        _db.Payments.Add(p);
        return p;
    }

    public async Task<Payment> DepositAsync(Encounter enc, decimal amount, PaymentMethod method, string? note)
    {
        if (enc.Type != EncounterType.Inpatient || enc.Status != EncounterStatus.Admitted)
            throw new BusinessException(L("Chỉ thu tạm ứng cho người bệnh đang điều trị nội trú."));
        if (amount <= 0 || amount % 1000 != 0) throw new BusinessException(L("Số tiền tạm ứng phải lớn hơn 0 và là bội số của 1.000 đ."));
        var p = await NewPaymentAsync(enc, PaymentKind.Deposit, method, amount, note);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Thu tạm ứng", "Payment", p.Id, enc.PatientId, $"{p.Number} – {amount.ToMoney()} đ");
        return p;
    }

    /// <summary>Thu trước các dịch vụ đã chỉ định (người bệnh thu phí ngoại trú phải đóng trước khi thực hiện)</summary>
    public async Task<Payment> PrepayAsync(Encounter enc, IReadOnlyCollection<int> chargeIds, PaymentMethod method)
    {
        if (enc.IsLocked || enc.Type != EncounterType.Outpatient) throw new BusinessException(L("Chỉ thu trước dịch vụ cho lượt khám ngoại trú chưa thanh toán."));
        if (enc.Category != PatientCategory.Fee) throw new BusinessException(L("Người bệnh BHYT không phải thu trước – chi phí cùng chi trả thanh toán khi kết thúc khám."));
        if (!chargeIds.Any()) throw new BusinessException(L("Chọn dịch vụ cần thu."));
        var charges = await _db.Charges.Where(c => c.EncounterId == enc.Id && chargeIds.Contains(c.Id) && !c.IsCancelled && c.PrepaymentId == null).ToListAsync();
        if (charges.Count != chargeIds.Distinct().Count()) throw new BusinessException(L("Có dịch vụ đã thu tiền hoặc đã hủy – tải lại trang."));
        var amount = BillingCalculator.PatientPart(enc, charges);
        if (amount <= 0) throw new BusinessException(L("Số tiền thu bằng 0."));
        var p = await NewPaymentAsync(enc, PaymentKind.Prepayment, method, amount, "Thu trước: " + string.Join(", ", charges.Select(c => c.Name)));
        await _db.SaveChangesAsync();
        foreach (var c in charges) c.PrepaymentId = p.Id;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Thu trước dịch vụ", "Payment", p.Id, enc.PatientId, $"{p.Number} – {amount.ToMoney()} đ");
        return p;
    }

    /// <summary>
    /// Quyết toán: chốt số tiền từng dòng chi phí, thu thêm phần còn thiếu hoặc hoàn trả phần thừa, khóa hồ sơ.
    /// </summary>
    public async Task<Payment?> SettleAsync(Encounter enc, PaymentMethod method)
    {
        if (enc.Status is not (EncounterStatus.ExamDone or EncounterStatus.Discharged))
            throw new BusinessException(enc.Type == EncounterType.Inpatient ? L("Người bệnh chưa ra viện – chưa quyết toán được.") : L("Bác sĩ chưa kết thúc khám – chưa thanh toán được."));
        var charges = await _db.Charges.Where(c => c.EncounterId == enc.Id).ToListAsync();
        var payments = await _db.Payments.Where(p => p.EncounterId == enc.Id).ToListAsync();
        var t = BillingCalculator.Compute(enc, charges, payments, _cfg);
        Payment? p = null;
        if (t.Due > 0) p = await NewPaymentAsync(enc, PaymentKind.Settlement, method, t.Due, "Thanh toán " + (enc.Type == EncounterType.Inpatient ? "ra viện" : "khám bệnh"));
        else if (t.Due < 0) p = await NewPaymentAsync(enc, PaymentKind.Refund, method, -t.Due, "Hoàn trả tiền thừa");
        enc.TotalCost = t.Total; enc.BhytCost = t.BhytBase; enc.InsurancePays = t.InsurancePays; enc.PatientCoPay = t.CoPay;
        enc.PatientSelfPay = t.SelfPay; enc.AppliedBenefitPct = t.AppliedBenefitPct;
        enc.Status = EncounterStatus.Settled; enc.SettledAt = DateTime.Now; enc.SettledById = _me.Id;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Quyết toán", "Encounter", enc.Id, enc.PatientId,
            $"{enc.Number} – tổng {t.Total.ToMoney()}, BHYT trả {t.InsurancePays.ToMoney()}, NB trả {t.PatientPays.ToMoney()}" + (p != null ? $" – {p.Kind.GetVietnameseName()} {p.Amount.ToMoney()}" : ""));
        return p;
    }

    public async Task CancelPaymentAsync(Payment p, string? reason)
    {
        if (p.IsCancelled) throw new BusinessException(L("Phiếu đã hủy."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy phiếu."));
        var enc = await _db.Encounters.FindAsync(p.EncounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (enc.Status == EncounterStatus.Settled) throw new BusinessException(L("Hồ sơ đã quyết toán – mở khóa hồ sơ trước khi hủy phiếu thu."));
        if (p.Kind == PaymentKind.Prepayment)
        {
            var charges = await _db.Charges.Where(c => c.PrepaymentId == p.Id).ToListAsync();
            var itemIds = charges.Where(c => c.ServiceOrderItemId != null).Select(c => c.ServiceOrderItemId!.Value).ToList();
            if (await _db.OrderItems.AnyAsync(i => itemIds.Contains(i.Id) && i.Status != OrderItemStatus.Ordered && i.Status != OrderItemStatus.Cancelled))
                throw new BusinessException(L("Có dịch vụ trong phiếu đã thực hiện – không hủy được phiếu thu."));
            foreach (var c in charges) c.PrepaymentId = null;
        }
        p.IsCancelled = true; p.CancelReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy phiếu thu", "Payment", p.Id, enc.PatientId, $"{p.Number} – {reason}");
    }

    /// <summary>Mở khóa hồ sơ đã quyết toán để điều chỉnh: hủy phiếu thanh toán / hoàn trả khi quyết toán, trả về trạng thái chờ thanh toán</summary>
    public async Task UnlockAsync(Encounter enc, string? reason)
    {
        if (enc.Status != EncounterStatus.Settled) throw new BusinessException(L("Hồ sơ chưa quyết toán."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do mở khóa."));
        if (enc.BhytBatchId != null) throw new BusinessException(L("Hồ sơ đã nằm trong lô XML gửi giám định BHYT – gỡ khỏi lô trước khi mở khóa."));
        if (await _db.Prescriptions.AnyAsync(p => p.EncounterId == enc.Id && p.Type == PrescriptionType.Outpatient && p.Status == PrescriptionStatus.Dispensed))
            await _audit.LogAsync("Cảnh báo mở khóa", "Encounter", enc.Id, enc.PatientId, "Đơn ngoại trú đã cấp phát");
        var settledAt = enc.SettledAt ?? DateTime.MinValue;
        foreach (var p in await _db.Payments.Where(p => p.EncounterId == enc.Id && !p.IsCancelled && (p.Kind == PaymentKind.Settlement || p.Kind == PaymentKind.Refund) && p.PaidAt >= settledAt.AddMinutes(-1)).ToListAsync())
        { p.IsCancelled = true; p.CancelReason = "Mở khóa hồ sơ: " + reason.Trim(); }
        enc.Status = enc.Type == EncounterType.Inpatient ? EncounterStatus.Discharged : EncounterStatus.ExamDone;
        enc.SettledAt = null; enc.SettledById = null;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Mở khóa hồ sơ", "Encounter", enc.Id, enc.PatientId, $"{enc.Number} – {reason}");
    }
}
