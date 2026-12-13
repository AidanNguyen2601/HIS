using Microsoft.AspNetCore.Mvc;
using HIS.Web.Services.Help;

namespace HIS.Web.Controllers;

/// <summary>Mục lục hướng dẫn: kịch bản nghiệp vụ và sổ tay. Mọi nhân viên đăng nhập đều đọc được.</summary>
public class HelpController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Flow(string id) => HelpContent.Flows.FirstOrDefault(f => f.Id == id) is { } flow ? View(flow) : NotFound();

    public IActionResult Guide(string id) => HelpContent.Chapters.FirstOrDefault(c => c.Id == id) is { } chapter ? View(chapter) : NotFound();
}
