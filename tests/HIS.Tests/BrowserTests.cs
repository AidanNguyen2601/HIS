using System.IO.Compression;
using System.Net;
using HIS.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Xunit;

namespace HIS.Tests;

/// <summary>
/// Ứng dụng nghe trên cổng thật, điều khiển bằng Chrome hoặc Edge có sẵn trên máy (không tải trình duyệt riêng).
/// Kiểm những phần chỉ chạy trong trình duyệt: grid.js và prefs.js.
/// </summary>
public sealed class BrowserApp : IAsyncLifetime
{
    private const string Password = "Kiemthu@2026x";
    private readonly TestDatabase _database = new();
    private WebApplicationFactory<Program>? _factory;
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private string _root = "";
    private readonly Dictionary<string, string> _states = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (_database.ConnectionString == "") return;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseSetting("ConnectionStrings:HisConnection", _database.ConnectionString)
            .UseSetting("His:OnlineBookingEnabled", "true")
            .UseSetting("His:PaymentSimulator", "true")
            .ConfigureLogging(l => l.ClearProviders()));
        _factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0)); // cổng trống bất kỳ
        _factory.StartServer();
        _root = _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        Assert.True(await DemoData.RunAsync(_factory.Services, NullLogger.Instance), "Không nạp được dữ liệu mẫu");

        _playwright = await Playwright.CreateAsync();
        var errors = new List<string>();
        foreach (var channel in new[] { "chrome", "msedge" })
        {
            try { _browser = await _playwright.Chromium.LaunchAsync(new() { Channel = channel }); break; }
            catch (PlaywrightException ex) { errors.Add(ex.Message.Split('\n')[0]); }
        }
        Assert.True(_browser != null, "Cần Chrome hoặc Edge: " + string.Join(" | ", errors));
    }

    public async Task DisposeAsync()
    {
        if (_browser != null) await _browser.DisposeAsync();
        _playwright?.Dispose();
        _factory?.Dispose();
        await _database.DisposeAsync();
    }

    /// <summary>Trang mới đã đăng nhập. Mỗi người chỉ đăng nhập một lần để không vượt giới hạn đăng nhập.</summary>
    public async Task<Tab> OpenAsync(string user)
    {
        var options = new BrowserNewContextOptions { BaseURL = _root, ViewportSize = new() { Width = 1400, Height = 900 } };
        if (_states.TryGetValue(user, out var state)) options.StorageState = state;
        var context = await _browser!.NewContextAsync(options);
        var page = await context.NewPageAsync();
        var tab = new Tab(context, page);
        if (state != null) return tab;

        await page.GotoAsync("/Account/Login");
        await page.FillAsync("[name=Username]", user);
        await page.FillAsync("[name=Password]", DbSeeder.DemoPassword);
        await page.PressAsync("[name=Password]", "Enter");
        await page.WaitForURLAsync(url => !url.EndsWith("/Account/Login"));
        if (page.Url.Contains("/Account/ChangePassword"))
        {
            await page.FillAsync("[name=CurrentPassword]", DbSeeder.DemoPassword);
            await page.FillAsync("[name=NewPassword]", Password);
            await page.FillAsync("[name=ConfirmPassword]", Password);
            await page.PressAsync("[name=ConfirmPassword]", "Enter");
            await page.WaitForURLAsync(url => !url.Contains("/Account/"));
        }
        _states[user] = await context.StorageStateAsync();
        return tab;
    }
}

/// <summary>Một thẻ trình duyệt; ghi lại mọi lỗi JavaScript để kiểm cuối mỗi bài</summary>
public sealed class Tab : IAsyncDisposable
{
    private readonly IBrowserContext _context;
    private readonly List<string> _errors = new();
    public IPage Page { get; }

    public Tab(IBrowserContext context, IPage page)
    {
        (_context, Page) = (context, page);
        page.PageError += (_, error) => _errors.Add($"{page.Url}: {error}");
        page.Dialog += async (_, dialog) => { _errors.Add($"{page.Url}: hộp thoại \"{dialog.Message}\""); await dialog.DismissAsync(); };
    }

    public void AssertNoScriptErrors() => Assert.True(_errors.Count == 0, string.Join("\n", _errors));
    public async ValueTask DisposeAsync() => await _context.DisposeAsync();

    /// <summary>Chữ của một cột ở các dòng đang hiện</summary>
    public async Task<string[]> ColumnAsync(int column) => await Page.EvaluateAsync<string[]>(
        "c => [...document.querySelectorAll('table[data-grid] tbody tr')].filter(r => r.offsetParent && r.cells.length > c).map(r => r.cells[c].textContent.replace(/\\s+/g, ' ').trim())", column);

    public ILocator Header(int column) => Page.Locator("table[data-grid] thead tr:first-child th").Nth(column);
    public ILocator Filter(int column) => Page.Locator("table[data-grid] thead tr.grid-filter th").Nth(column).Locator("input");
}

public class BrowserTests : IClassFixture<BrowserApp>
{
    private readonly BrowserApp _app;
    public BrowserTests(BrowserApp app) => _app = app;

    private static string Plain(string text) => new string(text.Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('Đ', 'D').Replace('đ', 'd').ToLowerInvariant();

    [DbFact]
    public async Task Short_list_sorts_and_filters_in_the_browser()
    {
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/Equipment");
        var original = await tab.ColumnAsync(1);
        Assert.True(original.Length > 1, "Cần ít nhất hai thiết bị mẫu");
        var vietnamese = StringComparer.Create(new System.Globalization.CultureInfo("vi-VN"), false);

        await tab.Header(1).ClickAsync();
        Assert.Equal(original.Order(vietnamese), await tab.ColumnAsync(1));
        await tab.Header(1).ClickAsync();
        Assert.Equal(original.OrderDescending(vietnamese), await tab.ColumnAsync(1));
        await tab.Header(1).ClickAsync();
        Assert.Equal(original, await tab.ColumnAsync(1));

        await tab.Page.ClickAsync(".grid-filter-toggle");
        await tab.Filter(1).FillAsync(Plain(original[0]));
        var shown = await tab.ColumnAsync(1);
        Assert.NotEmpty(shown);
        Assert.All(shown, text => Assert.Contains(Plain(original[0]), Plain(text)));

        // Tắt bộ lọc trả lại đủ dòng
        await tab.Page.ClickAsync(".grid-filter-toggle");
        Assert.Equal(original, await tab.ColumnAsync(1));
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Long_list_sorts_and_filters_on_the_server()
    {
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/Patients");

        await tab.Header(0).ClickAsync();
        await tab.Page.WaitForURLAsync(url => url.Contains("sort=0"));
        var codes = await tab.ColumnAsync(0);
        Assert.Equal(codes.Order(StringComparer.Ordinal), codes);

        var name = (await tab.ColumnAsync(1))[0];
        await tab.Page.ClickAsync(".grid-filter-toggle");
        await tab.Filter(1).FillAsync(Plain(name));
        await tab.Filter(1).PressAsync("Enter");
        await tab.Page.WaitForURLAsync(url => url.Contains("f1="));
        var names = await tab.ColumnAsync(1);
        Assert.NotEmpty(names);
        Assert.All(names, text => Assert.Contains(Plain(name), Plain(text)));
        // Trang tải lại vẫn giữ thứ tự sắp xếp và chữ đang lọc
        Assert.Contains("sort=0", tab.Page.Url);
        Assert.Equal(Plain(name), await tab.Filter(1).InputValueAsync());
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Booking_a_doctor_slot_on_the_web_forms()
    {
        await using var tab = await _app.OpenAsync("admin");
        var page = tab.Page;
        await page.GotoAsync("/Catalog/Schedules");
        var form = page.Locator("form[action*=AddSchedule]");
        var room = await form.Locator("select[name=roomId] option").First.GetAttributeAsync("value");
        foreach (var day in Enum.GetNames<DayOfWeek>()) await form.Locator($"input[value={day}]").CheckAsync();
        await form.Locator("button").ClickAsync();
        await page.WaitForSelectorAsync("form[action*=DeleteSchedule]");

        foreach (var (url, phone) in new[] { ("/Booking", "0944000111"), ("/Appointment", "0944000222") })
        {
            await page.GotoAsync(url);
            var booking = page.Locator("form:has([data-slot-picker])");
            await booking.Locator("[name=fullName]").FillAsync("Người Đặt Thử");
            await booking.Locator("[name=phone]").FillAsync(phone);
            await booking.Locator("[name=roomId]").SelectOptionAsync(room!);
            await booking.Locator("[name=doctorId] option").Nth(1).WaitForAsync(new() { State = WaitForSelectorState.Attached });
            await booking.Locator("[name=doctorId]").SelectOptionAsync(new SelectOptionValue { Index = 1 });
            // Ngày thứ ba trong danh sách: chắc chắn ở phía trước, mọi khung còn chỗ
            var days = booking.Locator("[data-part=day] select");
            await days.Locator("option").Nth(2).WaitForAsync(new() { State = WaitForSelectorState.Attached });
            await days.SelectOptionAsync(new SelectOptionValue { Index = 2 });
            var date = await days.InputValueAsync();
            await booking.Locator("[data-part=slots] label", new() { HasTextString = "08:30" }).ClickAsync();
            Assert.False(await booking.Locator("[data-part=time]").IsVisibleAsync());
            Assert.Equal(date + "T08:30", await booking.Locator("[name=scheduledAt]").InputValueAsync());
            await booking.Locator("button", new() { HasTextRegex = new("Đặt") }).ClickAsync();
            await page.WaitForSelectorAsync("text=/LH\\d{4}-\\d+/");
        }

        // Khai chuyên khoa và ảnh cho bác sĩ: trang đặt lịch chuyển sang chọn chuyên khoa -> bác sĩ -> khung giờ
        await page.GotoAsync("/Catalog/Specialties");
        var create = page.Locator("form[action*=SaveSpecialty]").Last;
        await create.Locator("[name=name]").FillAsync("Tim mạch");
        await create.Locator("button").ClickAsync();
        await page.WaitForSelectorAsync("text=/Đã lưu/");
        var profile = page.Locator("form[action*=SaveDoctor]").First;
        await profile.Locator("[name=specialtyId]").SelectOptionAsync(new SelectOptionValue { Label = "Tim mạch" });
        await profile.Locator("[name=photo]").SetInputFilesAsync(new FilePayload { Name = "bs.png", MimeType = "image/png", Buffer = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==") });
        await profile.Locator("button").ClickAsync();
        await page.Locator("form[action*=SaveDoctor] img").First.WaitForAsync();

        await page.GotoAsync("/Booking");
        var picker = page.Locator("[data-specialty-picker]");
        await page.FillAsync("[name=fullName]", "Người Đặt Chuyên Khoa");
        await page.FillAsync("[name=phone]", "0944000333");
        await picker.Locator("[data-part=specialty]").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await picker.Locator("[data-part=doctors] button img").First.WaitForAsync();
        await picker.Locator("[data-part=doctors] button").First.ClickAsync();
        var dates = picker.Locator("[data-part=day] select");
        await dates.Locator("option").Nth(3).WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await dates.SelectOptionAsync(new SelectOptionValue { Index = 3 });
        await picker.Locator("[data-part=slots] label", new() { HasTextString = "09:00" }).ClickAsync();
        await page.Locator("form:has([data-specialty-picker]) button.btn-primary").ClickAsync();

        // Bước bảo hiểm và thanh toán qua cổng giả lập
        await page.WaitForURLAsync(url => url.Contains("/Checkout"));
        await page.CheckAsync("[name=coverage][value=private]");
        await page.FillAsync("[name=insurer]", "Bảo hiểm Thử");
        await page.FillAsync("[name=policyNo]", "HD-002");
        await page.Locator("form button.btn-primary").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("/Checkout/Simulator"));
        await page.ClickAsync("button[value=true]");
        await page.WaitForSelectorAsync("text=Thanh toán thành công");
        await page.ClickAsync("text=Xem lịch hẹn");
        await page.WaitForSelectorAsync("text=/Đã thanh toán/");
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Hidden_column_and_favourite_survive_a_reload()
    {
        // Cài đặt lưới lưu theo người dùng, nên dùng bảng không bài nào khác đụng tới
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/Catalog/Services");
        var header = tab.Header(1);
        var title = (await header.InnerTextAsync()).Trim();

        await tab.Page.ClickAsync(".grid-bar [data-bs-auto-close=outside]");
        var saved = tab.Page.WaitForResponseAsync(r => r.Request.Method == "POST" && r.Url.Contains("Preference"));
        await tab.Page.Locator(".grid-bar .dropdown-menu").GetByLabel(title, new() { Exact = true }).UncheckAsync();
        await saved;
        Assert.False(await header.IsVisibleAsync());

        saved = tab.Page.WaitForResponseAsync(r => r.Request.Method == "POST" && r.Url.Contains("Preference"));
        await tab.Page.ClickAsync(".fav-title");
        await saved;

        await tab.Page.ReloadAsync();
        Assert.False(await tab.Header(1).IsVisibleAsync());
        Assert.True(await tab.Page.Locator(".menu [data-group=favorites] a[href='/Catalog/Services']").CountAsync() == 1);
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Excel_button_downloads_the_whole_filtered_list()
    {
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/Patients");
        var download = await tab.Page.RunAndWaitForDownloadAsync(() => tab.Page.ClickAsync(".grid-export"));
        Assert.EndsWith(".xlsx", download.SuggestedFilename);
        using var file = new MemoryStream();
        await (await download.CreateReadStreamAsync()).CopyToAsync(file); // ZipArchive cần luồng tua lại được
        using var zip = new ZipArchive(file);
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var rows = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync()).Descendants().Count(e => e.Name.LocalName == "row");
        // Nhiều dòng hơn một trang: nút xuất lấy cả danh sách
        Assert.True(rows > (await tab.ColumnAsync(0)).Length + 1, $"Tệp chỉ có {rows} dòng");
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Excel_button_is_absent_for_roles_that_may_not_export()
    {
        await using var tab = await _app.OpenAsync("bsnoi");
        await tab.Page.GotoAsync("/Patients");
        await tab.Page.Locator(".grid-bar").WaitForAsync();
        Assert.Equal(0, await tab.Page.Locator(".grid-export").CountAsync());
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Common_screens_load_without_script_errors()
    {
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/");
        // Đúng các trang người dùng mở được từ menu
        var urls = await tab.Page.EvaluateAsync<string[]>("() => [...new Set([...document.querySelectorAll('.menu a[href^=\"/\"]')].map(a => a.getAttribute('href')))]");
        Assert.True(urls.Length > 20, $"Menu chỉ có {urls.Length} mục");
        var failures = new List<string>();
        foreach (var url in urls)
        {
            try
            {
                var response = await tab.Page.GotoAsync(url);
                if (response?.Ok != true) failures.Add($"{url}: {response?.Status}");
            }
            catch (PlaywrightException ex) { failures.Add($"{url}: {ex.Message.Split('\n')[0]}"); }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        tab.AssertNoScriptErrors();
    }

    [DbFact]
    public async Task Dark_mode_menu_shortcuts_and_page_sizes()
    {
        await using var tab = await _app.OpenAsync("admin");
        await tab.Page.GotoAsync("/Patients");
        await tab.Page.Locator(".grid-size select").WaitForAsync();
        var sizes = await tab.Page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.grid-size select option')].map(o => o.value).filter(v => v !== 'custom')");
        Assert.Equal(new[] { "20", "50", "100" }, sizes);

        // Phím tắt đóng / mở mọi nhóm menu, thu gọn menu
        await tab.Page.Keyboard.PressAsync("Alt+Shift+KeyC");
        Assert.Equal(0, await tab.Page.Locator(".menu-group:not(.collapsed)").CountAsync());
        await tab.Page.Keyboard.PressAsync("Alt+Shift+KeyE");
        Assert.Equal(0, await tab.Page.Locator(".menu-group.collapsed").CountAsync());
        await tab.Page.Keyboard.PressAsync("Alt+Shift+KeyM");
        Assert.True(await tab.Page.EvaluateAsync<bool>("() => document.documentElement.hasAttribute('data-menu-mini')"));
        await tab.Page.ClickAsync(".menu-tools [data-ui-action=menu-mini]");
        Assert.False(await tab.Page.EvaluateAsync<bool>("() => document.documentElement.hasAttribute('data-menu-mini')"));

        // Chế độ tối giữ nguyên sau khi tải lại trang
        await tab.Page.ClickAsync("[data-bs-target='#uiSettings']");
        await tab.Page.ClickAsync("label[for=ui-theme-dark]");
        await tab.Page.ReloadAsync();
        Assert.Equal("dark", await tab.Page.EvaluateAsync<string>("() => document.documentElement.getAttribute('data-bs-theme')"));
        var background = await tab.Page.EvaluateAsync<int[]>("() => getComputedStyle(document.body).backgroundColor.match(/\\d+/g).slice(0, 3).map(Number)");
        Assert.True(background.Sum() < 150, "Nền trang chưa tối: " + string.Join(",", background));
        tab.AssertNoScriptErrors();
    }
}
