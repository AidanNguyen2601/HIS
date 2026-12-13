using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Thu ngân viện phí</summary>
[Authorize(Roles = AppRoles.Finance)]
public class BillingController : Controller
{
    private readonly HisDbContext _db;
    private readonly BillingService _billing;
    public BillingController(HisDbContext db, BillingService billing) { _db = db; _billing = billing; }

    /// <summary>tab: due (chờ thanh toán) | prepay (thu phí chờ đóng tiền CLS) | inpatient | settled</summary>
    public async Task<IActionResult> Index(string? tab, string? q, DateTime? date)
    {
        tab ??= "due";
        var query = _db.Encounters.Include(e => e.Patient).Include(e => e.Department).AsQueryable();
        var d = (date ?? DateTime.Today).Date;
        query = tab switch
        {
            "prepay" => query.Where(e => e.Category == PatientCategory.Fee && e.Type == EncounterType.Outpatient && !e.IsEmergency
                                         && (e.Status == EncounterStatus.Waiting || e.Status == EncounterStatus.InExam)
                                         && e.Charges.Any(c => !c.IsCancelled && c.PrepaymentId == null && c.ServiceOrderItemId != null)),
            "inpatient" => query.Where(e => e.Status == EncounterStatus.Admitted),
            "settled" => query.Where(e => e.Status == EncounterStatus.Settled && e.SettledAt >= d && e.SettledAt < d.AddDays(1)),
            _ => query.Where(e => e.Status == EncounterStatus.ExamDone || e.Status == EncounterStatus.Discharged)
        };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var p = Search.Pattern(q);
            query = query.Where(e => EF.Functions.ILike(e.Patient!.FullName, p) || e.Number == q.Trim() || e.Patient.Code == q.Trim().ToUpper());
        }
        var list = (await Grids.Billing(tab == "settled").ApplyAsync(query, HttpContext, 50, x => x.OrderBy(e => e.EndedAt ?? e.ReceivedAt))).Items.ToList();
        ViewBag.Tab = tab; ViewBag.Q = q; ViewBag.Date = d;
        ViewBag.Counts = new Dictionary<string, int>
        {
            ["due"] = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.ExamDone || e.Status == EncounterStatus.Discharged),
            ["prepay"] = await _db.Encounters.CountAsync(e => e.Category == PatientCategory.Fee && e.Type == EncounterType.Outpatient && !e.IsEmergency
                                         && (e.Status == EncounterStatus.Waiting || e.Status == EncounterStatus.InExam)
                                         && e.Charges.Any(c => !c.IsCancelled && c.PrepaymentId == null && c.ServiceOrderItemId != null)),
            ["inpatient"] = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.Admitted),
        };
        return View(list);
    }

    public async Task<IActionResult> Details(int id) => View(await _billing.GetBillAsync(id));

    [HttpPost]
    public async Task<IActionResult> Prepay(int id, int[] chargeIds, PaymentMethod method)
    {
        var enc = await _db.Encounters.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        var p = await _billing.PrepayAsync(enc, chargeIds, method);
        TempData["Success"] = L("Đã thu {0} đ – phiếu {1}.", p.Amount.ToMoney(), p.Number);
        return RedirectToAction(nameof(Receipt), new { id = p.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Deposit(int id, decimal amount, PaymentMethod method, string? note)
    {
        var enc = await _db.Encounters.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        var p = await _billing.DepositAsync(enc, amount, method, note);
        TempData["Success"] = L("Đã thu tạm ứng {0} đ – phiếu {1}.", p.Amount.ToMoney(), p.Number);
        return RedirectToAction(nameof(Receipt), new { id = p.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Settle(int id, PaymentMethod method)
    {
        var enc = await _db.Encounters.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        var p = await _billing.SettleAsync(enc, method);
        TempData["Success"] = p == null ? L("Đã quyết toán hồ sơ {0} – không phát sinh thu / chi thêm.", enc.Number)
            : p.Kind == PaymentKind.Refund ? L("Đã quyết toán – hoàn trả người bệnh {0} đ (phiếu {1}).", p.Amount.ToMoney(), p.Number)
            : L("Đã quyết toán – thu {0} đ (phiếu {1}).", p.Amount.ToMoney(), p.Number);
        return p == null ? RedirectToAction(nameof(Details), new { id }) : RedirectToAction(nameof(Receipt), new { id = p.Id });
    }

    [HttpPost]
    public async Task<IActionResult> CancelPayment(int paymentId, string? reason)
    {
        var p = await _db.Payments.FindAsync(paymentId) ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        await _billing.CancelPaymentAsync(p, reason);
        TempData["Success"] = L("Đã hủy phiếu {0}.", p.Number);
        return RedirectToAction(nameof(Details), new { id = p.EncounterId });
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin + "," + AppRoles.Director + "," + AppRoles.Cashier)]
    public async Task<IActionResult> Unlock(int id, string? reason)
    {
        var enc = await _db.Encounters.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        await _billing.UnlockAsync(enc, reason);
        TempData["Success"] = L("Đã mở khóa hồ sơ {0}. Điều chỉnh xong cần quyết toán lại.", enc.Number);
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Phiếu thu / phiếu chi</summary>
    public async Task<IActionResult> Receipt(int id)
    {
        var p = await _db.Payments.Include(x => x.Encounter).ThenInclude(e => e!.Patient).Include(x => x.Cashier).FirstOrDefaultAsync(x => x.Id == id);
        return p == null ? NotFound() : View(p);
    }

    /// <summary>Ghi số hóa đơn điện tử đã xuất trên phần mềm hóa đơn (chưa kết nối tự động)</summary>
    [HttpPost]
    public async Task<IActionResult> SetInvoice(int id, string? invoiceNo)
    {
        var p = await _db.Payments.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        if (p.IsCancelled) throw new BusinessException(L("Phiếu đã hủy."));
        invoiceNo = invoiceNo?.Trim();
        if (invoiceNo is { Length: > 50 }) throw new BusinessException(L("Số hóa đơn dài quá 50 ký tự."));
        p.InvoiceNo = string.IsNullOrEmpty(invoiceNo) ? null : invoiceNo;
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã lưu số hóa đơn cho phiếu {0}.", p.Number);
        return RedirectToAction(nameof(Receipt), new { id });
    }

    /// <summary>Bảng kê chi phí KCB (mẫu 01/BV)</summary>
    public async Task<IActionResult> Statement(int id) => View(await _billing.GetBillAsync(id));

    /// <summary>Sổ thu tiền theo ngày</summary>
    public async Task<IActionResult> Cashbook(DateTime? from, DateTime? to, int? cashierId)
    {
        var f = (from ?? DateTime.Today).Date; var t = (to ?? DateTime.Today).Date.AddDays(1);
        var query = _db.Payments.Include(p => p.Encounter).ThenInclude(e => e!.Patient).Include(p => p.Cashier).Where(p => p.PaidAt >= f && p.PaidAt < t);
        if (cashierId.HasValue) query = query.Where(p => p.CashierId == cashierId);
        ViewBag.From = f; ViewBag.To = t.AddDays(-1); ViewBag.CashierId = cashierId;
        ViewBag.Cashiers = await _db.Users.Where(u => u.Role == AppRoles.Cashier || u.Role == AppRoles.Admin).OrderBy(u => u.FullName).ToListAsync();
        // Dòng tổng tính trên mọi phiếu khớp bộ lọc, không chỉ trang đang xem
        var grid = Grids.Cashbook;
        var filtered = grid.Filter(query, Request);
        ViewBag.Totals = await filtered.Where(p => !p.IsCancelled).GroupBy(p => p.Kind)
            .Select(g => new { g.Key, Sum = g.Sum(p => p.Amount), Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => (x.Sum, x.Count));
        return View((await grid.PageAsync(filtered, HttpContext, 50, x => x.OrderBy(p => p.PaidAt))).Items.ToList());
    }
}
