using static HIS.Web.Infrastructure.Lang;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using HIS.Web.Infrastructure;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>
/// Đổi các dòng đang hiện trên một lưới thành tệp Excel. Chỉ vai trò trong His:ExportRoles được xuất.
/// Quyền tính chung cho mọi lưới: tên lưới do trình duyệt gửi lên nên không dùng làm căn cứ phân quyền.
/// Mỗi lần xuất đều ghi nhật ký.
/// </summary>
public class ExportController : Controller
{
    private readonly AuditService _audit;
    private readonly HisSettings _settings;
    public ExportController(AuditService audit, IOptions<HisSettings> settings) => (_audit, _settings) = (audit, settings.Value);

    public record Table(string[] Head, bool[] Numeric, string[][] Rows);

    [HttpPost, RequestFormLimits(ValueLengthLimit = 16 * 1024 * 1024)]
    public async Task<IActionResult> Xlsx(string grid, string data)
    {
        if (!_settings.CanExport(User)) return StatusCode(StatusCodes.Status403Forbidden);

        Table? table = null;
        try { table = JsonSerializer.Deserialize<Table>(data ?? "", JsonSerializerOptions.Web); }
        catch (JsonException) { }
        if (table?.Head == null || table.Numeric == null || table.Rows == null || table.Rows.Any(r => r == null)
            || table.Head.Length is 0 or > 100 || table.Rows.Length > 20000 || !System.Text.RegularExpressions.Regex.IsMatch(grid ?? "", "^[a-z0-9-]{1,60}$"))
            return BadRequest(L("Dữ liệu xuất không hợp lệ."));

        await _audit.LogAsync("Xuất Excel", "Grid", null, null, $"{grid}: {table.Rows.Length} dòng");
        return File(XlsxWriter.Write(table.Head, table.Numeric, table.Rows),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{grid}-{DateTime.Now:yyyyMMdd-HHmm}.xlsx");
    }
}
