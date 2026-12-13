using static HIS.Web.Infrastructure.Lang;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Models.Entities;

namespace HIS.Web.Infrastructure;

public static class FormatExtensions
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    public static string ToMoney(this decimal v) => v.ToString("N0", Vi);
    /// <summary>Che dữ liệu định danh trong danh sách, chỉ giữ vài ký tự cuối</summary>
    public static string Mask(this string? v, int visible = 4) =>
        string.IsNullOrEmpty(v) ? "" : v.Length <= visible ? v : new string('•', 4) + v[^visible..];
    public static string ToQty(this decimal v) => v.ToString("#,##0.###", Vi);
    public static string ToPct(this decimal v) => v.ToString("0.#", Vi) + "%";
    public static string ToShortMoney(this decimal v) =>
        Math.Abs(v) >= 1_000_000_000 ? (v / 1_000_000_000m).ToString("0.##", Vi) + Lang.L(" tỷ")
        : Math.Abs(v) >= 1_000_000 ? (v / 1_000_000m).ToString("0.#", Vi) + Lang.L(" tr")
        : v.ToString("N0", Vi);
    public static string ToDate(this DateTime v) => v.ToString("dd/MM/yyyy");
    public static string ToDate(this DateTime? v) => v?.ToString("dd/MM/yyyy") ?? "";
    public static string ToShortDate(this DateTime v) => v.ToString("dd/MM");
    public static string ToDateTime(this DateTime v) => v.ToString("dd/MM/yyyy HH:mm");
    /// <summary>Số không định dạng (dùng cho input type=number)</summary>
    public static string Raw(this decimal v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    public static string Iso(this DateTime v) => v.ToString("yyyy-MM-dd");
    public static string IsoLocal(this DateTime v) => v.ToString("yyyy-MM-ddTHH:mm");
    public static string ToTime(this DateTime v) => v.ToString("HH:mm");
    public static string ToDateTime(this DateTime? v) => v?.ToString("dd/MM/yyyy HH:mm") ?? "";
    public static string Raw(this decimal? v) => v?.ToString("0.###", CultureInfo.InvariantCulture) ?? "";
    public static string GetDisplayName(this Enum value) => Lang.L(value.GetVietnameseName());

    /// <summary>Tên tiếng Việt, dùng cho dữ liệu lưu xuống CSDL (nhật ký, lịch sử sửa)</summary>
    public static string GetVietnameseName(this Enum value)
    {
        var m = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return m?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
    }
}

/// <summary>Màu nhãn trạng thái (Bootstrap)</summary>
public static class Badges
{
    public static string Css(EncounterStatus s) => s switch
    {
        EncounterStatus.Waiting => "text-bg-secondary",
        EncounterStatus.InExam => "text-bg-primary",
        EncounterStatus.ExamDone => "text-bg-warning",
        EncounterStatus.Admitted => "text-bg-info",
        EncounterStatus.Discharged => "text-bg-warning",
        EncounterStatus.Settled => "text-bg-success",
        _ => "text-bg-dark"
    };
    public static string Css(OrderItemStatus s) => s switch
    {
        OrderItemStatus.Ordered => "text-bg-secondary", OrderItemStatus.InProgress => "text-bg-primary",
        OrderItemStatus.Completed => "text-bg-success", _ => "text-bg-dark"
    };
    public static string Css(PrescriptionStatus s) => s switch
    {
        PrescriptionStatus.Pending => "text-bg-warning", PrescriptionStatus.Dispensed => "text-bg-success", _ => "text-bg-dark"
    };
    public static string Css(PatientCategory c) => c == PatientCategory.Bhyt ? "text-bg-success" : "text-bg-light border";
}

public static class ClaimsExtensions
{
    public const string FullNameClaim = "FullName";
    public const string DepartmentClaim = "DepartmentId";
    public static int GetUserId(this ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    public static string GetFullName(this ClaimsPrincipal u) => u.FindFirstValue(FullNameClaim) ?? u.Identity?.Name ?? "";
    public static int? GetDepartmentId(this ClaimsPrincipal u) => int.TryParse(u.FindFirstValue(DepartmentClaim), out var d) ? d : null;
    public static string GetRole(this ClaimsPrincipal u) => u.FindFirstValue(ClaimTypes.Role) ?? "";
    public static bool IsAdmin(this ClaimsPrincipal u) => u.IsInRole(AppRoles.Admin);
    public static bool InAny(this ClaimsPrincipal u, string roles) => roles.Split(',').Any(u.IsInRole);
    public static bool IsDoctor(this ClaimsPrincipal u) => u.IsInRole(AppRoles.Doctor);
}

public class PagedList<T>
{
    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public PagedList(IReadOnlyList<T> items, int totalCount, int page, int pageSize)
    { Items = items; TotalCount = totalCount; Page = page; PageSize = pageSize; }
    public static PagedList<T> Create(IReadOnlyList<T> all, int page, int pageSize)
    {
        var pages = Math.Max(1, (int)Math.Ceiling(all.Count / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        return new PagedList<T>(all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count, page, pageSize);
    }
}

/// <summary>
/// Bắt BusinessException ở mọi action: báo lỗi nghiệp vụ (TempData["Error"]) và quay lại trang trước,
/// thay vì hiện trang lỗi hệ thống.
/// </summary>
public class BusinessExceptionFilter : Microsoft.AspNetCore.Mvc.Filters.IExceptionFilter
{
    private readonly Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory _tempData;
    public BusinessExceptionFilter(Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory tempData) => _tempData = tempData;

    public void OnException(Microsoft.AspNetCore.Mvc.Filters.ExceptionContext context)
    {
        var message = Describe(context.Exception);
        if (message == null) return;
        var http = context.HttpContext;
        // Phần mềm trung gian gọi API: trả mã lỗi thay vì chuyển trang
        if (http.Request.Path.StartsWithSegments("/api"))
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ObjectResult(new { error = message }) { StatusCode = 409 };
            context.ExceptionHandled = true;
            return;
        }
        _tempData.GetTempData(http)["Error"] = message;
        var referer = http.Request.Headers.Referer.ToString();
        var back = Uri.TryCreate(referer, UriKind.Absolute, out var u) && u.Host == http.Request.Host.Host ? u.PathAndQuery : "/";
        context.Result = new Microsoft.AspNetCore.Mvc.LocalRedirectResult(back);
        context.ExceptionHandled = true;
    }

    private static string? Describe(Exception ex) => ex switch
    {
        HIS.Web.Services.BusinessException => ex.Message, // đã dịch nơi ném lỗi
        DbUpdateConcurrencyException => Lang.L("Dữ liệu vừa được người khác thay đổi. Chưa lưu gì – tải lại trang rồi thực hiện lại."),
        // 23505: trùng khóa duy nhất; 40001 / 40P01: hai giao dịch chặn nhau
        _ when Postgres(ex)?.SqlState is "23505" => Lang.L("Dữ liệu bị trùng (có thể do người khác vừa tạo). Chưa lưu gì – tải lại trang và kiểm tra."),
        _ when Postgres(ex)?.SqlState is "40001" or "40P01" => Lang.L("Hệ thống đang bận xử lý cùng dữ liệu. Chưa lưu gì – thử lại."),
        _ => null
    };

    private static Npgsql.PostgresException? Postgres(Exception? ex)
    {
        for (; ex != null; ex = ex.InnerException)
            if (ex is Npgsql.PostgresException p) return p;
        return null;
    }
}

/// <summary>
/// Mỗi request ghi dữ liệu (POST) chạy trong một transaction: nghiệp vụ nhiều bước (phiếu kho + bút toán + cập nhật đơn hàng)
/// hoặc thành công trọn vẹn, hoặc rollback toàn bộ khi có lỗi.
/// </summary>
public class TransactionFilter : Microsoft.AspNetCore.Mvc.Filters.IAsyncActionFilter
{
    /// <summary>Action đặt HttpContext.Items[RollbackKey] = true khi bắt lỗi nghiệp vụ và hiển thị lại form → hủy mọi thay đổi đã ghi</summary>
    public const string RollbackKey = "his.rollback";
    private readonly HIS.Web.Data.HisDbContext _db;
    public TransactionFilter(HIS.Web.Data.HisDbContext db) => _db = db;

    public async Task OnActionExecutionAsync(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context, Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
    {
        if (HttpMethods.IsGet(context.HttpContext.Request.Method)) { await next(); return; }
        await using var tx = await _db.Database.BeginTransactionAsync();
        var executed = await next();
        var rollback = context.HttpContext.Items.ContainsKey(RollbackKey);
        if (!rollback && (executed.Exception == null || executed.ExceptionHandled)) await tx.CommitAsync();
        else await tx.RollbackAsync();
    }
}

public static class ControllerExtensions
{
    /// <summary>Hủy giao dịch của request hiện tại và bỏ các thay đổi đang theo dõi (dùng khi hiển thị lại form có lỗi)</summary>
    public static void Rollback(this Microsoft.AspNetCore.Mvc.Controller c, HIS.Web.Data.HisDbContext db)
    {
        c.HttpContext.Items[TransactionFilter.RollbackKey] = true;
        db.ChangeTracker.Clear();
    }
}

/// <summary>Đọc số tiền bằng chữ tiếng Việt (dùng trên phiếu thu / chi, hóa đơn)</summary>
public static class VietnameseNumber
{
    private static readonly string[] Digits = { "không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín" };
    private static readonly string[] Units = { "", " nghìn", " triệu", " tỷ", " nghìn tỷ", " triệu tỷ" };

    private static string Triple(int n, bool full)
    {
        int h = n / 100, t = n / 10 % 10, u = n % 10;
        var parts = new List<string>();
        if (full || h > 0) parts.Add(Digits[h] + " trăm");
        if (t == 0) { if (u > 0 && (full || h > 0)) parts.Add("lẻ"); }
        else if (t == 1) parts.Add("mười");
        else parts.Add(Digits[t] + " mươi");
        if (u > 0)
        {
            if (u == 1 && t > 1) parts.Add("mốt");
            else if (u == 5 && t > 0) parts.Add("lăm");
            else if (u == 4 && t > 1) parts.Add("tư");
            else parts.Add(Digits[u]);
        }
        return string.Join(" ", parts);
    }

    public static string ToWords(decimal amount)
    {
        var n = (long)Math.Round(Math.Abs(amount), 0);
        if (n == 0) return "Không đồng.";
        var groups = new List<int>();
        while (n > 0) { groups.Add((int)(n % 1000)); n /= 1000; }
        var parts = new List<string>();
        for (var i = groups.Count - 1; i >= 0; i--)
        {
            if (groups[i] == 0) continue;
            parts.Add(Triple(groups[i], i < groups.Count - 1) + Units[i]);
        }
        var s = string.Join(" ", parts).Trim();
        return (amount < 0 ? "Âm " : "") + char.ToUpper(s[0]) + s[1..] + " đồng.";
    }
}
