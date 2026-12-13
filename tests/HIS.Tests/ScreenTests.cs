using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Xunit;

namespace HIS.Tests;

public class DemoWebApp : WebApp
{
    protected override bool Demo => true;
}

/// <summary>Rà soát mọi màn hình theo từng vai trò trên dữ liệu mẫu đầy đủ</summary>
public class ScreenTests : IClassFixture<DemoWebApp>
{
    private readonly DemoWebApp _app;
    public ScreenTests(DemoWebApp app) => _app = app;

    private const int PerRoute = 3;

    private static bool Skip(string href) => href.Length == 0 || href[0] != '/' || href.StartsWith("//")
        || href.StartsWith("/Account/Logout") || href.StartsWith("/Language") || href.StartsWith("/help/") || href.StartsWith("/lib/")
        || href.StartsWith("/Portal") || href.Contains("/Download");

    // Nhóm các địa chỉ chỉ khác mã số để không đi qua hàng trăm hồ sơ giống nhau
    private static string Route(string url)
    {
        var path = url.Split('?', '#')[0];
        return string.Join("/", path.Split('/').Select(p => int.TryParse(p, out _) ? "#" : p))
            + string.Join("", url.Split('?', '#').Skip(1).Take(1).SelectMany(q => q.Split('&')).Select(p => "&" + p.Split('=')[0]));
    }

    private static int Rows(Page page) => page.Document.QuerySelectorAll(".content table tbody tr").Length;

    private static string? DefaultQuery(IHtmlFormElement form)
    {
        var fields = new List<string>();
        foreach (var field in form.QuerySelectorAll("input[name], select[name], textarea[name]"))
        {
            var name = field.GetAttribute("name")!;
            var type = field.GetAttribute("type")?.ToLowerInvariant();
            if (type is "checkbox" or "radio" && !field.HasAttribute("checked")) continue;
            var value = field is IHtmlSelectElement select
                ? (select.QuerySelector("option[selected]") ?? select.QuerySelector("option")) is { } option ? option.GetAttribute("value") ?? option.TextContent : ""
                : field.GetAttribute("value") ?? "";
            fields.Add($"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}");
        }
        return fields.Count == 0 ? null : string.Join("&", fields);
    }

    [DbTheory]
    [InlineData("admin")]
    [InlineData("giamdoc")]
    [InlineData("tiepdon")]
    [InlineData("bsnoi")]
    [InlineData("bsnoitru")]
    [InlineData("dieuduong")]
    [InlineData("xetnghiem")]
    [InlineData("cdha")]
    [InlineData("duoc")]
    [InlineData("thungan")]
    [InlineData("giamdinh")]
    public async Task Every_screen_offered_to_a_role_works(string user)
    {
        var session = await _app.LoginAsync(user);
        var failures = new List<string>();
        var visited = new Dictionary<string, int>();
        var queue = new Queue<(string Url, string From, int Depth)>();
        queue.Enqueue(("/", "-", 0));
        var seen = new HashSet<string> { "/" };
        var pages = 0;

        while (queue.Count > 0)
        {
            var (url, from, depth) = queue.Dequeue();
            var page = await session.GetAsync(url);
            pages++;
            if ((int)page.Status >= 400 || page.Path.Contains("AccessDenied") || page.Path.Contains("/Account/Login"))
            {
                failures.Add($"{url} → {(int)page.Status} {page.Path.Split('?')[0]} (liên kết ở {from})");
                continue;
            }
            if (page.ContentType != "text/html") continue;

            foreach (var form in page.Document.QuerySelectorAll("form").OfType<IHtmlFormElement>())
            {
                if (!string.Equals(form.GetAttribute("method") ?? "get", "get", StringComparison.OrdinalIgnoreCase)) continue;
                if (DefaultQuery(form) is not { } query) continue;
                var action = form.GetAttribute("action") is { Length: > 0 } a ? a : url.Split('?')[0];
                if (Skip(action)) continue;
                var target = action.Split('?')[0] + "?" + query;
                var filtered = await session.GetAsync(target);
                if ((int)filtered.Status >= 400) failures.Add($"lọc {target} → {(int)filtered.Status}");
                // Lọc với đúng các giá trị đang hiện phải ra cùng kết quả với trang chưa lọc
                else if (!url.Contains('?') && action.Split('?')[0] == url && Rows(filtered) != Rows(page))
                    failures.Add($"lọc mặc định ở {url} ra {Rows(filtered)} dòng, trang gốc {Rows(page)} dòng ({query})");
            }

            if (depth >= 3) continue;
            foreach (var link in page.Document.QuerySelectorAll("a[href]"))
            {
                var href = link.GetAttribute("href")!.Split('#')[0];
                if (Skip(href) || !seen.Add(href)) continue;
                var route = Route(href);
                visited[route] = visited.GetValueOrDefault(route) + 1;
                if (visited[route] <= PerRoute) queue.Enqueue((href, url, depth + 1));
            }
        }

        Assert.True(failures.Count == 0, $"{user}: {failures.Count} lỗi trên {pages} trang\n - " + string.Join("\n - ", failures.Distinct()));
        Assert.True(pages > 10, $"{user}: chỉ đi được {pages} trang");
    }
}
