using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HIS.Web.Infrastructure;

namespace HIS.Web.Services.Help;

/// <summary>Một đoạn văn của tài liệu hướng dẫn, viết sẵn hai ngôn ngữ cạnh nhau</summary>
public record Text(string Vi, string En)
{
    public static implicit operator Text((string Vi, string En) t) => new(t.Vi, t.En);
    public override string ToString() => Lang.Code == "en" ? En : Vi;
}

/// <summary>Trang được dẫn tới. Đường dẫn dạng /Controller/Action?...</summary>
public record PageLink(Text Label, string Url);

/// <summary>Một bước của kịch bản: ai làm, làm gì, ở trang nào</summary>
public record Step(Text Who, Text Title, Text Detail, params PageLink[] Links);

public record Flow(string Id, Text Title, Text Summary, Text Result, Step[] Steps);

/// <summary>Một mục của sổ tay. Shot là tên ảnh trong wwwroot/help/{vi|en}/ (không kèm .jpg)</summary>
public record Section(Text Heading, Text[] Items, string? Shot = null, PageLink? Link = null);

public record Chapter(string Id, Text Title, Text Intro, Section[] Sections);

/// <summary>Đọc [Authorize] của trang đích để chỉ hiện link người đang xem mở được</summary>
public static class HelpAccess
{
    public static MethodInfo? FindAction(string url)
    {
        var parts = url.Split('?')[0].Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var controller = parts.Length > 0 ? parts[0] : "Home";
        var action = parts.Length > 1 ? parts[1] : "Index";
        var type = typeof(HelpAccess).Assembly.GetType($"HIS.Web.Controllers.{controller}Controller")
                   ?? typeof(HelpAccess).Assembly.GetTypes().FirstOrDefault(t => t.Name == controller + "Controller");
        return type?.GetMethods().FirstOrDefault(m => m.Name == action && m.GetCustomAttribute<HttpPostAttribute>() == null);
    }

    public static bool CanOpen(ClaimsPrincipal user, string url)
    {
        var action = FindAction(url);
        if (action == null) return false;
        if (action.GetCustomAttribute<AllowAnonymousAttribute>() != null || action.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() != null) return true;
        // Cổng người bệnh dùng đăng nhập riêng
        if (action.DeclaringType!.Name == "PortalController") return false;
        return action.GetCustomAttributes<AuthorizeAttribute>().Concat(action.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>())
            .All(a => a.Roles == null || user.InAny(a.Roles));
    }
}
