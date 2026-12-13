using System.Net;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using HIS.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace HIS.Tests;

/// <summary>Cả ứng dụng chạy trong bộ nhớ trên một CSDL tạm, với đúng cấu hình an toàn mặc định</summary>
public class WebApp : IAsyncLifetime
{
    public TestDatabase Database { get; } = new();
    private WebApplicationFactory<Program>? _factory;
    private readonly Dictionary<string, Session> _sessions = new();
    protected virtual bool Demo => false;
    protected virtual IEnumerable<(string Key, string Value)> Settings => Array.Empty<(string, string)>();

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        if (Database.ConnectionString == "") return;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { foreach (var (key, value) in Settings) b.UseSetting(key, value); b
            .UseSetting("ConnectionStrings:HisConnection", Database.ConnectionString)
            .ConfigureLogging(l => l.ClearProviders()); });
        _ = _factory.Services;
        if (Demo) Assert.True(await DemoData.RunAsync(_factory.Services, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance), "Không nạp được dữ liệu mẫu");
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        await Database.DisposeAsync();
    }

    /// <summary>Phiên đã đăng nhập; lần đầu đổi mật khẩu mẫu đúng như người dùng thật. Dùng lại để không vượt giới hạn đăng nhập.</summary>
    public async Task<Session> LoginAsync(string user)
    {
        if (_sessions.TryGetValue(user, out var existing)) return existing;
        var session = new Session(_factory!.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }));
        var page = await session.PostAsync("/Account/Login", "/Account/Login", ("Username", user), ("Password", DbSeeder.DemoPassword));
        if (page.Path.StartsWith("/Account/ChangePassword"))
            page = await session.PostAsync("/Account/ChangePassword", "/Account/ChangePassword",
                ("CurrentPassword", DbSeeder.DemoPassword), ("NewPassword", "Kiemthu@2026x"), ("ConfirmPassword", "Kiemthu@2026x"));
        Assert.False(page.Path.StartsWith("/Account/"), $"Đăng nhập {user} không thành: đang ở {page.Path}");
        return _sessions[user] = session;
    }

    public HttpClient CreateClient() => _factory!.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    public IServiceProvider Services => _factory!.Services;

    public Session Anonymous() => new(_factory!.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }));
}

/// <summary>Trang nhận được sau khi đi hết các lần chuyển hướng</summary>
public sealed record Page(HttpStatusCode Status, string Path, string Raw, string ContentType)
{
    private IHtmlDocument? _document;
    private string? _text;
    /// <summary>Nội dung đã giải mã thực thể HTML, để tìm chữ</summary>
    public string Html => _text ??= WebUtility.HtmlDecode(Raw);
    public IHtmlDocument Document => _document ??= new HtmlParser().ParseDocument(Raw);
}

public sealed class Session
{
    private readonly HttpClient _http;
    public Session(HttpClient http) => _http = http;

    public async Task<Page> GetAsync(string url) => await FollowAsync(url, await _http.GetAsync(url));

    /// <summary>Gửi biểu mẫu kèm mã chống giả mạo lấy từ trang <paramref name="from"/></summary>
    public async Task<Page> PostAsync(string url, string from, params (string Name, string? Value)[] fields)
    {
        var token = (await GetAsync(from)).Document.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value") ?? "";
        var data = fields.Append(("__RequestVerificationToken", token)).Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2 ?? ""));
        return await FollowAsync(url, await _http.PostAsync(url, new FormUrlEncodedContent(data)));
    }

    /// <summary>Gửi biểu mẫu và nhận nguyên nội dung trả về (tệp tải xuống)</summary>
    public async Task<(HttpStatusCode Status, byte[] Body)> PostBytesAsync(string url, string from, params (string Name, string? Value)[] fields)
    {
        var token = (await GetAsync(from)).Document.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value") ?? "";
        var data = fields.Append(("__RequestVerificationToken", token)).Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2 ?? ""));
        var response = await _http.PostAsync(url, new FormUrlEncodedContent(data));
        return (response.StatusCode, await response.Content.ReadAsByteArrayAsync());
    }

    private async Task<Page> FollowAsync(string url, HttpResponseMessage response)
    {
        for (var hops = 0; (int)response.StatusCode is >= 300 and < 400 && hops < 8; hops++)
        {
            var next = response.Headers.Location!;
            url = next.IsAbsoluteUri ? next.PathAndQuery : next.OriginalString;
            response = await _http.GetAsync(url);
        }
        return new Page(response.StatusCode, url, await response.Content.ReadAsStringAsync(), response.Content.Headers.ContentType?.MediaType ?? "");
    }
}
