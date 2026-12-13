using static HIS.Web.Infrastructure.Lang;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

public record LabValue(string Code, string? Value);
public record IntegrationResult(int OrderItemId, List<LabValue>? Results, string? ResultText, string? Conclusion, string? StudyUrl);

/// <summary>Xác thực bằng khóa ở tiêu đề X-Api-Key (cấu hình His:IntegrationApiKey; để trống = tắt API)</summary>
public class ApiKeyFilter : IAuthorizationFilter
{
    private readonly HisSettings _cfg;
    public ApiKeyFilter(IOptions<HisSettings> cfg) => _cfg = cfg.Value;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var expected = _cfg.IntegrationApiKey;
        if (string.IsNullOrWhiteSpace(expected)) { context.Result = new NotFoundResult(); return; }
        var given = context.HttpContext.Request.Headers["X-Api-Key"].ToString();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(expected))))
            context.Result = new UnauthorizedResult();
    }
}

/// <summary>
/// API JSON cho phần mềm trung gian của máy xét nghiệm và PACS. Kết quả nhận về ở trạng thái CHƯA DUYỆT:
/// kỹ thuật viên / bác sĩ kiểm tra rồi mới duyệt trên HIS. Đây không phải giao thức HL7 / DICOM.
/// </summary>
[AllowAnonymous, IgnoreAntiforgeryToken, ServiceFilter(typeof(ApiKeyFilter))]
[Route("api/integration")]
public class IntegrationController : Controller
{
    private readonly HisDbContext _db;
    private readonly ParaclinicalService _paraclinical;
    private readonly AuditService _audit;
    public IntegrationController(HisDbContext db, ParaclinicalService paraclinical, AuditService audit) { _db = db; _paraclinical = paraclinical; _audit = audit; }

    private static readonly ServiceGroup[] ImagingGroups = { ServiceGroup.Imaging, ServiceGroup.Functional };

    /// <summary>Danh sách chỉ định chờ kết quả: kind = lab | imaging</summary>
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string kind = "lab")
    {
        var query = _db.OrderItems.Include(i => i.ServiceItem).ThenInclude(s => s!.Parameters).Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter).ThenInclude(e => e!.Patient)
            .Where(i => (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress) && i.ServiceOrder!.Encounter!.Status != EncounterStatus.Cancelled);
        query = kind == "imaging" ? query.Where(i => ImagingGroups.Contains(i.ServiceItem!.Group)) : query.Where(i => i.ServiceItem!.Group == ServiceGroup.Lab);
        var items = await query.OrderBy(i => i.Id).Take(500).AsSplitQuery().ToListAsync();
        var list = new List<object>();
        foreach (var i in items)
        {
            var e = i.ServiceOrder!.Encounter!;
            // Người bệnh thu phí chưa đóng tiền thì chưa đưa vào danh sách làm việc
            try { await _paraclinical.EnsurePaidAsync(i, e); } catch (BusinessException) { continue; }
            var p = e.Patient!;
            list.Add(new
            {
                orderItemId = i.Id, encounter = e.Number, patientCode = p.Code, patientName = p.FullName, dateOfBirth = p.DateOfBirth.Iso(), gender = (int)p.Gender,
                serviceCode = i.ServiceItem!.Code, serviceName = i.ServiceItem.Name, orderedAt = i.ServiceOrder.OrderedAt,
                parameters = i.ServiceItem.Parameters.OrderBy(x => x.SortOrder).Select(x => new { code = x.Code, name = x.Name, unit = x.Unit })
            });
        }
        return Json(list);
    }

    [HttpPost("results")]
    public async Task<IActionResult> Results([FromBody] IntegrationResult? input)
    {
        if (input == null || !ModelState.IsValid) return BadRequest(new { error = "JSON không hợp lệ." });
        try
        {
            var item = await _db.OrderItems.Include(i => i.ServiceItem).ThenInclude(s => s!.Parameters).Include(i => i.Results).Include(i => i.ServiceOrder).ThenInclude(o => o!.Encounter)
                .FirstOrDefaultAsync(i => i.Id == input.OrderItemId) ?? throw new BusinessException(L("Không tìm thấy chỉ định."));
            var enc = item.ServiceOrder!.Encounter!;
            if (item.Status == OrderItemStatus.Completed) throw new BusinessException(L("Kết quả đã duyệt, không nhận thêm."));
            if (enc.Status == EncounterStatus.Cancelled) throw new BusinessException(L("Hồ sơ đã hủy."));
            var url = input.StudyUrl?.Trim();
            if (!string.IsNullOrEmpty(url) && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)))
                throw new BusinessException(L("studyUrl phải là địa chỉ http hoặc https."));

            if (item.ServiceItem!.Group == ServiceGroup.Lab)
            {
                var parameters = item.ServiceItem.Parameters;
                var unknown = (input.Results ?? new()).Where(r => parameters.All(p => p.Code != r.Code)).Select(r => r.Code).ToList();
                if (input.Results is not { Count: > 0 }) throw new BusinessException(L("Thiếu results."));
                if (unknown.Any()) throw new BusinessException(L("Mã chỉ số không thuộc dịch vụ: ") + string.Join(", ", unknown));
                // Giữ các chỉ số đã có mà lần gửi này không nhắc tới
                var values = item.Results.ToDictionary(r => r.LabParameterId, r => (string?)r.Value);
                foreach (var r in input.Results) values[parameters.First(p => p.Code == r.Code).Id] = r.Value;
                await _paraclinical.SaveLabAsync(item, enc, values, input.Conclusion ?? item.Conclusion, approve: false);
            }
            else if (ImagingGroups.Contains(item.ServiceItem.Group))
                await _paraclinical.SaveImagingAsync(item, enc, input.ResultText, input.Conclusion, approve: false);
            else throw new BusinessException(L("Chỉ nhận kết quả xét nghiệm, chẩn đoán hình ảnh, thăm dò chức năng."));

            if (!string.IsNullOrEmpty(url)) { item.StudyUrl = url; await _db.SaveChangesAsync(); }
            await _audit.LogAsync("Nhận kết quả qua API", "ServiceOrderItem", item.Id, enc.PatientId, $"{enc.Number} – {item.ServiceItem.Code}");
            return Json(new { orderItemId = item.Id, status = "received", approved = false });
        }
        catch (BusinessException ex)
        {
            this.Rollback(_db);
            return BadRequest(new { error = ex.Message });
        }
    }
}
