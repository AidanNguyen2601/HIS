using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Cận lâm sàng: danh sách chờ thực hiện, nhập & duyệt kết quả xét nghiệm / CĐHA / TDCN / thủ thuật</summary>
[Authorize(Roles = AppRoles.Paraclinical + "," + AppRoles.Director + "," + AppRoles.Nurse + "," + AppRoles.Doctor)]
public class ParaclinicalController : Controller
{
    private readonly HisDbContext _db;
    private readonly ParaclinicalService _cls;
    private readonly AuditService _audit;
    public ParaclinicalController(HisDbContext db, ParaclinicalService cls, AuditService audit) { _db = db; _cls = cls; _audit = audit; }

    /// <summary>kind: lab | imaging | procedure</summary>
    public async Task<IActionResult> Index(string? kind, string? status, DateTime? date, string? q)
    {
        kind ??= User.IsInRole(AppRoles.ImagingTech) ? "imaging" : User.IsInRole(AppRoles.LabTech) ? "lab" : User.IsInRole(AppRoles.Nurse) ? "procedure" : "lab";
        status ??= "pending";
        var query = _db.OrderItems.Include(i => i.ServiceItem).Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter).ThenInclude(e => e!.Patient)
            .Include(i => i.ServiceOrder).ThenInclude(o => o!.Department).Include(i => i.PerformedBy)
            .Where(i => i.ServiceOrder!.Encounter!.Status != EncounterStatus.Cancelled);
        query = kind switch
        {
            "imaging" => query.Where(i => i.ServiceItem!.Group == ServiceGroup.Imaging || i.ServiceItem.Group == ServiceGroup.Functional),
            "procedure" => query.Where(i => i.ServiceItem!.Group == ServiceGroup.Procedure || i.ServiceItem.Group == ServiceGroup.Transport),
            _ => query.Where(i => i.ServiceItem!.Group == ServiceGroup.Lab)
        };
        if (status == "pending") query = query.Where(i => i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress);
        else
        {
            var d = (date ?? DateTime.Today).Date;
            query = query.Where(i => i.Status == OrderItemStatus.Completed && i.ResultAt >= d && i.ResultAt < d.AddDays(1));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var p = Search.Pattern(q);
            query = query.Where(i => EF.Functions.ILike(i.ServiceOrder!.Encounter!.Patient!.FullName, p) || i.ServiceOrder.Encounter.Number == q.Trim() || i.ServiceOrder.Number == q.Trim().ToUpper());
        }
        var items = (await Grids.Paraclinical.ApplyAsync(query, HttpContext, 50,
            x => x.OrderByDescending(i => i.ServiceOrder!.Encounter!.IsEmergency).ThenBy(i => i.ServiceOrder!.OrderedAt))).Items.ToList();
        // Trạng thái đóng tiền của người bệnh thu phí ngoại trú
        var itemIds = items.Select(i => i.Id).ToList();
        ViewBag.Paid = (await _db.Charges.Where(c => c.ServiceOrderItemId != null && itemIds.Contains(c.ServiceOrderItemId.Value) && !c.IsCancelled)
            .Select(c => new { Id = c.ServiceOrderItemId!.Value, c.PrepaymentId }).ToListAsync()).ToDictionary(x => x.Id, x => x.PrepaymentId != null);
        ViewBag.Kind = kind; ViewBag.Status = status; ViewBag.Date = (date ?? DateTime.Today).Date; ViewBag.Q = q;
        return View(items);
    }

    private async Task<ServiceOrderItem> LoadAsync(int id) =>
        await _db.OrderItems.Include(i => i.ServiceItem).ThenInclude(s => s!.Parameters).Include(i => i.Results)
            .Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter).ThenInclude(e => e!.Patient)
            .Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter).ThenInclude(e => e!.MainIcd)
            .Include(i => i.ServiceOrder).ThenInclude(o => o!.Doctor).Include(i => i.ServiceOrder).ThenInclude(o => o!.Department)
            .Include(i => i.PerformedBy).Include(i => i.ApprovedBy)
            .FirstOrDefaultAsync(i => i.Id == id) ?? throw new BusinessException(L("Không tìm thấy chỉ định."));

    public async Task<IActionResult> Result(int id)
    {
        var item = await LoadAsync(id);
        await _audit.LogAsync("Xem kết quả CLS", "ServiceOrderItem", id, item.ServiceOrder!.Encounter!.PatientId, item.ServiceItem!.Name);
        return View(item);
    }

    [HttpPost, Authorize(Roles = AppRoles.Paraclinical + "," + AppRoles.Nurse)]
    public async Task<IActionResult> Start(int id)
    {
        var item = await LoadAsync(id);
        await _cls.StartAsync(item, item.ServiceOrder!.Encounter!);
        TempData["Success"] = L("Bắt đầu thực hiện: {0}.", item.ServiceItem!.Name);
        return RedirectToAction(nameof(Result), new { id });
    }

    [HttpPost, Authorize(Roles = AppRoles.Paraclinical + "," + AppRoles.Nurse)]
    public async Task<IActionResult> Result(int id, Dictionary<int, string?> values, string? resultText, string? conclusion, bool approve)
    {
        var item = await LoadAsync(id);
        var enc = item.ServiceOrder!.Encounter!;
        if (item.ServiceItem!.Group == ServiceGroup.Lab && item.ServiceItem.Parameters.Any())
            await _cls.SaveLabAsync(item, enc, values, conclusion, approve);
        else
            await _cls.SaveImagingAsync(item, enc, resultText, conclusion, approve);
        await _audit.LogAsync(approve ? "Duyệt kết quả CLS" : "Lưu kết quả CLS", "ServiceOrderItem", id, enc.PatientId, item.ServiceItem.Name);
        TempData["Success"] = approve ? L("Đã duyệt kết quả – bác sĩ chỉ định xem được trên bệnh án.") : L("Đã lưu nháp kết quả.");
        return approve ? RedirectToAction(nameof(Index), new { kind = item.ServiceItem.Group == ServiceGroup.Lab ? "lab" : item.ServiceItem.Group is ServiceGroup.Procedure or ServiceGroup.Transport ? "procedure" : "imaging" })
                       : RedirectToAction(nameof(Result), new { id });
    }

    public async Task<IActionResult> Print(int id) => View(await LoadAsync(id));

    /// <summary>Nhãn mã vạch dán ống bệnh phẩm; mã là số phiếu chỉ định, máy xét nghiệm gửi lại đúng mã này. id = một dòng chỉ định của phiếu.</summary>
    public async Task<IActionResult> Labels(int id, int count = 1)
    {
        var item = await LoadAsync(id);
        var order = await _db.ServiceOrders.Include(o => o.Encounter).ThenInclude(e => e!.Patient).Include(o => o.Items).ThenInclude(i => i.ServiceItem)
            .FirstAsync(o => o.Id == item.ServiceOrderId);
        ViewBag.Count = Math.Clamp(count, 1, 10);
        await _audit.LogAsync("In nhãn ống mẫu", "ServiceOrder", order.Id, order.Encounter!.PatientId, order.Number);
        return View(order);
    }
}
