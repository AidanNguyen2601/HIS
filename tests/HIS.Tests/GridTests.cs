using System.IO.Compression;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HIS.Tests;

/// <summary>Sắp xếp, lọc theo cột, phân trang tại máy chủ và xuất Excel của các lưới</summary>
public class GridTests : IClassFixture<DemoWebApp>
{
    private readonly DemoWebApp _app;
    public GridTests(DemoWebApp app) => _app = app;

    [DbTheory]
    [InlineData("/Patients", "patients")]
    [InlineData("/Catalog/Icd", "icd")]
    [InlineData("/Pharmacy/Transactions", "stock-tx")]
    [InlineData("/Reports/Audit", "audit")]
    [InlineData("/Billing", "billing")]
    [InlineData("/Billing?tab=settled", "billing")]
    [InlineData("/Billing/Cashbook", "cashbook")]
    [InlineData("/Paraclinical", "paraclinical")]
    [InlineData("/Paraclinical?status=done", "paraclinical")]
    [InlineData("/Shift", "shifts")]
    [InlineData("/Archive", "archive")]
    [InlineData("/Insurance", "insurance-pending")]
    [InlineData("/Insurance/Rejections", "rejections")]
    [InlineData("/Alerts", "alerts")]
    [InlineData("/Blood?all=true", "blood")]
    [InlineData("/Antibiotic", "antibiotic-done")]
    public async Task Every_column_sorts_and_filters_in_the_database(string url, string grid)
    {
        var session = await _app.LoginAsync("admin");
        var table = (await session.GetAsync(url)).Document.QuerySelector($"table[data-grid={grid}]");
        Assert.NotNull(table);
        var columns = table!.GetAttribute("data-grid-cols")?.Split(',').Select(int.Parse).ToList();
        Assert.True(columns?.Count > 0, $"{url}: lưới {grid} chưa phân trang tại máy chủ");
        var headers = table.QuerySelectorAll("thead th").Length;
        Assert.All(columns!, c => Assert.True(c < headers, $"{url}: cột {c} không có trên bảng ({headers} cột)"));

        var join = url.Contains('?') ? "&" : "?";
        var failures = new List<string>();
        // Chữ, số, ngày, so sánh, ký tự đặc biệt của LIKE: mọi kiểu cột phải dịch được sang SQL
        var inputs = new[] { "a", "1", "1.000", ">=1", "<5", "12/2026", ">1/1/2026", "<=31/12/2030", "2026", "50%_\\'", "đã" };
        foreach (var c in columns!)
        {
            foreach (var query in inputs.Select(v => $"f{c}={Uri.EscapeDataString(v)}&sort={c}").Append($"sort={c}&dir=desc&page=2").Append($"all=1&sort={c}"))
            {
                var page = await session.GetAsync(url + join + query);
                if ((int)page.Status != 200) failures.Add($"{query} → {(int)page.Status}");
            }
        }
        Assert.True(failures.Count == 0, $"{url}\n - " + string.Join("\n - ", failures));
    }

    [DbFact]
    public async Task Filtering_and_paging_cover_the_whole_list()
    {
        var session = await _app.LoginAsync("admin");
        using var db = _app.Database.Create();
        var total = await db.Patients.CountAsync();
        var oldest = await db.Patients.OrderBy(p => p.Id).FirstAsync();

        static List<string> Codes(Page p) => p.Document.QuerySelectorAll("table[data-grid=patients] tbody tr td:first-child a").Select(a => a.TextContent).ToList();

        var found = await session.GetAsync($"/Patients?f0={oldest.Code}");
        Assert.Equal(new[] { oldest.Code }, Codes(found));
        Assert.StartsWith("1,1,1", found.Document.QuerySelector("table[data-grid=patients]")!.GetAttribute("data-grid-server"));

        var everyone = Codes(await session.GetAsync("/Patients?all=1&sort=0"));
        Assert.Equal(total, everyone.Count);
        Assert.Equal(everyone.Order(StringComparer.Ordinal), everyone);
        Assert.Empty(Codes(await session.GetAsync("/Patients?f2=khong-phai-ngay")));
    }

    [DbTheory]
    [InlineData(false)] // gõ đủ dấu
    [InlineData(true)]  // gõ không dấu, chữ thường
    public async Task Text_filter_ignores_Vietnamese_diacritics(bool plain)
    {
        var session = await _app.LoginAsync("admin");
        using var db = _app.Database.Create();
        var patient = (await db.Patients.AsNoTracking().ToListAsync()).First(p => p.FullName.Contains('Đ'));
        var typed = plain ? Plain(patient.FullName) : patient.FullName;
        var page = await session.GetAsync($"/Patients?all=1&f1={Uri.EscapeDataString(typed)}");
        Assert.Contains(page.Document.QuerySelectorAll("table[data-grid=patients] tbody tr td:first-child a"), a => a.TextContent == patient.Code);
    }

    private static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('Đ', 'D').ToLowerInvariant();

    [DbFact]
    public async Task Cashbook_totals_count_every_matching_receipt_not_just_the_page()
    {
        var session = await _app.LoginAsync("admin");
        const string url = "/Billing/Cashbook?from=2000-01-01&to=2100-01-01";
        static string Totals(Page p) => string.Join("|", p.Document.QuerySelectorAll("table[data-grid=cashbook] tr.fw-bold td.num").Select(c => c.TextContent.Trim()));

        var all = await session.GetAsync(url + "&all=1");
        // Sắp xếp và sang trang khác không làm đổi dòng cộng
        Assert.Equal(Totals(all), Totals(await session.GetAsync(url + "&sort=1&dir=desc")));
        Assert.Equal(Totals(all), Totals(await session.GetAsync(url + "&page=2")));
        using var db = _app.Database.Create();
        Assert.Equal(await db.Payments.CountAsync(), all.Document.QuerySelectorAll("table[data-grid=cashbook] tr td:first-child a").Length);
    }

    [DbFact]
    public async Task Excel_export_writes_the_rows_and_is_audited()
    {
        var session = await _app.LoginAsync("admin");
        var data = JsonSerializer.Serialize(new { head = new[] { "Mã", "Số tiền" }, numeric = new[] { false, true }, rows = new[] { new[] { "=1+1 <&>", "1.234.000" }, new[] { "0012", "12,5" } } });
        var response = await session.PostBytesAsync("/Export/Xlsx", "/Patients", ("grid", "patients"), ("data", data));
        Assert.Equal(200, (int)response.Status);

        using var zip = new ZipArchive(new MemoryStream(response.Body));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = await reader.ReadToEndAsync();
        System.Xml.Linq.XDocument.Parse(sheet);
        Assert.Contains("=1+1 &lt;&amp;&gt;", sheet);
        Assert.Contains("<v>1234000</v>", sheet);
        Assert.Contains("<v>12.5</v>", sheet);
        Assert.Contains(">0012</t>", sheet);
        Assert.DoesNotContain("<f>", sheet);

        var bad = await session.PostBytesAsync("/Export/Xlsx", "/Patients", ("grid", "patients"), ("data", "không phải JSON"));
        Assert.Equal(400, (int)bad.Status);
        using var db = _app.Database.Create();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "Xuất Excel" && a.Detail == "patients: 2 dòng"));
    }

    [DbFact]
    public async Task Only_export_roles_may_download_a_list()
    {
        var doctor = await _app.LoginAsync("bsnoi");
        var page = await doctor.GetAsync("/Patients");
        Assert.Equal("0", page.Document.Body!.GetAttribute("data-export"));

        var data = JsonSerializer.Serialize(new { head = new[] { "Mã" }, numeric = new[] { false }, rows = new[] { new[] { "1" } } });
        var response = await doctor.PostBytesAsync("/Export/Xlsx", "/Patients", ("grid", "patients"), ("data", data));
        Assert.Equal(403, (int)response.Status);

        var admin = await _app.LoginAsync("admin");
        Assert.Equal("1", (await admin.GetAsync("/Patients")).Document.Body!.GetAttribute("data-export"));
    }
}

/// <summary>Tham số action / controller trùng tên giá trị định tuyến: biểu mẫu gửi lên bị bỏ qua mà không báo lỗi</summary>
public class RouteNameTests
{
    [Fact]
    public void No_action_parameter_hides_behind_a_route_value()
    {
        var bad = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetParameters(), (m, p) => (Method: m, Parameter: p))
            .Where(x => x.Parameter.Name!.ToLowerInvariant() is "action" or "controller" or "area"
                        && !x.Parameter.GetCustomAttributes(false).Any(a => a is Microsoft.AspNetCore.Mvc.ModelBinding.IBindingSourceMetadata))
            .Select(x => $"{x.Method.DeclaringType!.Name}.{x.Method.Name}({x.Parameter.Name})").ToList();
        Assert.True(bad.Count == 0, "Đặt [FromQuery(Name = …)] hoặc [FromForm(Name = …)] cho: " + string.Join(", ", bad));
    }
}
