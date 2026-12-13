using AngleSharp.Html.Dom;
using Xunit;

namespace HIS.Tests;

/// <summary>Mở từng màn hình sửa rồi bấm Lưu mà không đổi gì: phải lưu được và giá trị giữ nguyên</summary>
public class SaveTests : IClassFixture<DemoWebApp>
{
    private readonly DemoWebApp _app;
    public SaveTests(DemoWebApp app) => _app = app;

    // Trình duyệt gửi đúng những giá trị này khi bấm nút của biểu mẫu
    private static List<(string, string?)> Fields(IHtmlFormElement form)
    {
        var fields = new List<(string, string?)>();
        foreach (var field in form.QuerySelectorAll("input[name], select[name], textarea[name]"))
        {
            var name = field.GetAttribute("name")!;
            if (name == "__RequestVerificationToken" || field.HasAttribute("disabled")) continue;
            var type = field.GetAttribute("type")?.ToLowerInvariant();
            if (type is "file" or "submit" or "button" || (type is "checkbox" or "radio" && !field.HasAttribute("checked"))) continue;
            var value = field switch
            {
                IHtmlSelectElement s => (s.QuerySelector("option[selected]") ?? s.QuerySelector("option")) is { } o ? o.GetAttribute("value") ?? o.TextContent : "",
                IHtmlTextAreaElement t => t.DefaultValue,
                _ => field.GetAttribute("value") ?? (type == "checkbox" ? "on" : "")
            };
            fields.Add((name, value));
        }
        return fields;
    }

    [DbFact]
    public async Task Admin_adds_and_removes_a_doctors_weekly_shifts()
    {
        var session = await _app.LoginAsync("admin");
        const string list = "/Catalog/Schedules";
        var form = (await session.GetAsync(list)).Document;
        var doctor = form.QuerySelector("select[name=doctorId] option")!.GetAttribute("value");
        var room = form.QuerySelector("select[name=roomId] option")!.GetAttribute("value");
        (string, string?)[] shift = { ("doctorId", doctor), ("roomId", room), ("weekdays", "Monday"), ("weekdays", "Sunday"), ("start", "08:00"), ("end", "11:30") };

        var added = await session.PostAsync("/Catalog/AddSchedule", list, shift);
        var rows = added.Document.QuerySelectorAll("table[data-grid=doctor-schedules] tbody tr");
        Assert.Equal(2, rows.Length);
        Assert.Contains("08:00 – 11:30", added.Html);

        // Thêm trùng giờ bị từ chối, không tạo thêm dòng
        await session.PostAsync("/Catalog/AddSchedule", list, shift);
        Assert.Equal(2, (await session.GetAsync(list)).Document.QuerySelectorAll("form[action*=DeleteSchedule]").Length);

        foreach (var id in (await session.GetAsync(list)).Document.QuerySelectorAll("form[action*=DeleteSchedule] input[name=id]").Select(i => i.GetAttribute("value")).ToList())
            await session.PostAsync("/Catalog/DeleteSchedule", list, ("id", id));
        Assert.Empty((await session.GetAsync(list)).Document.QuerySelectorAll("form[action*=DeleteSchedule]"));
    }

    [DbTheory]
    [InlineData("/Catalog/Departments", "/Catalog/EditDepartment/")]
    [InlineData("/Catalog/Rooms", "/Catalog/EditRoom/")]
    [InlineData("/Catalog/Beds", "/Catalog/EditBed/")]
    [InlineData("/Catalog/Services", "/Catalog/EditService/")]
    [InlineData("/Catalog/Drugs", "/Catalog/EditDrug/")]
    [InlineData("/Catalog/Suppliers", "/Catalog/EditSupplier/")]
    [InlineData("/Users", "/Users/Edit/")]
    [InlineData("/Patients", "/Patients/Edit/")]
    [InlineData("/Equipment", "/Equipment/Edit/")]
    public async Task Saving_an_unchanged_record_succeeds(string list, string edit)
    {
        var session = await _app.LoginAsync("admin");
        var links = (await session.GetAsync(list)).Document.QuerySelectorAll(".content a[href]").Select(a => a.GetAttribute("href")!).ToList();
        // Trang sửa có thể nằm sau trang chi tiết (hồ sơ bệnh nhân, thiết bị)
        if (!links.Any(l => l.StartsWith(edit)))
            foreach (var detail in links.Where(l => l.Contains("/Details/")).Take(3).ToList())
                links.AddRange((await session.GetAsync(detail)).Document.QuerySelectorAll(".content a[href]").Select(a => a.GetAttribute("href")!));
        var targets = links.Where(l => l.StartsWith(edit) && l.Split('/', '=').Last() != "0").Distinct().ToList();
        Assert.True(targets.Count > 0, $"Không thấy liên kết sửa {edit} ở {list}");

        var failures = new List<string>();
        foreach (var url in targets)
        {
            var page = await session.GetAsync(url);
            var form = page.Document.QuerySelectorAll(".content form").OfType<IHtmlFormElement>()
                .Where(f => string.Equals(f.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.QuerySelectorAll("input[name], select[name]").Length).FirstOrDefault();
            if (form == null) { failures.Add($"{url}: không có biểu mẫu lưu"); continue; }
            var before = Fields(form);
            var action = form.GetAttribute("action") is { Length: > 0 } a ? a : url;
            var saved = await session.PostAsync(action, url, before.ToArray());
            var errors = string.Join(" | ", saved.Document.QuerySelectorAll(".alert-danger, .validation-summary-errors, .field-validation-error").Select(e => e.TextContent.Trim()).Where(t => t.Length > 0));
            if ((int)saved.Status >= 400 || errors.Length > 0) { failures.Add($"{url}: {(int)saved.Status} {errors}"); continue; }
            var again = (await session.GetAsync(url)).Document.QuerySelectorAll(".content form").OfType<IHtmlFormElement>()
                .Where(f => string.Equals(f.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.QuerySelectorAll("input[name], select[name]").Length).First();
            var changed = before.Except(Fields(again)).Select(f => f.Item1).ToList();
            if (changed.Count > 0) failures.Add($"{url}: lưu xong giá trị đổi ở {string.Join(", ", changed)}");
        }
        Assert.True(failures.Count == 0, $"{failures.Count}/{targets.Count} bản ghi lỗi:\n - " + string.Join("\n - ", failures));
    }
}
