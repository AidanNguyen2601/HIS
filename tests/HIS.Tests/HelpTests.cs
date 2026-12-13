using System.Security.Claims;
using HIS.Web.Models.Entities;
using HIS.Web.Services.Help;
using Xunit;

namespace HIS.Tests;

public class HelpTests
{
    private static IEnumerable<PageLink> Links() =>
        HelpContent.Flows.SelectMany(f => f.Steps).SelectMany(s => s.Links)
            .Concat(HelpContent.Chapters.SelectMany(c => c.Sections).Where(s => s.Link != null).Select(s => s.Link!));

    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "HIS.Web"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "HIS.Web", "wwwroot");
    }

    [Fact]
    public void Every_link_points_to_an_existing_page() =>
        Assert.All(Links(), l => Assert.True(HelpAccess.FindAction(l.Url) != null, "Không có trang " + l.Url));

    [Fact]
    public void Every_screenshot_exists_in_both_languages() =>
        Assert.All(HelpContent.Chapters.SelectMany(c => c.Sections).Where(s => s.Shot != null), s =>
        {
            foreach (var lang in new[] { "vi", "en" })
                Assert.True(File.Exists(Path.Combine(WebRoot(), "help", lang, s.Shot + ".jpg")), $"Thiếu ảnh help/{lang}/{s.Shot}.jpg");
        });

    [Fact]
    public void Page_ids_are_unique()
    {
        Assert.Equal(HelpContent.Flows.Length, HelpContent.Flows.Select(f => f.Id).Distinct().Count());
        Assert.Equal(HelpContent.Chapters.Length, HelpContent.Chapters.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Links_follow_the_permissions_of_the_target_page()
    {
        static ClaimsPrincipal As(string role) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role) }, "test"));
        Assert.True(HelpAccess.CanOpen(As(AppRoles.Cashier), "/Billing"));
        Assert.False(HelpAccess.CanOpen(As(AppRoles.Doctor), "/Billing"));
        Assert.False(HelpAccess.CanOpen(As(AppRoles.Pharmacist), "/Catalog/Services"));
        Assert.True(HelpAccess.CanOpen(As(AppRoles.Pharmacist), "/Catalog/Drugs"));
        Assert.True(HelpAccess.CanOpen(As(AppRoles.Cashier), "/Queue/Display"));
    }
}
