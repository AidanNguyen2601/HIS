using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Services;

namespace HIS.Web.Infrastructure;

/// <summary>Trạng thái một lưới phân trang ở máy chủ, để thẻ &lt;table data-grid&gt; trên trang mang theo cho grid.js</summary>
public sealed record GridState(int Page, int TotalPages, int Total, int Size, int[] Columns, int? SortColumn, bool Descending, bool Truncated)
{
    public static string Key(string grid) => "his.grid:" + grid;
}

/// <summary>
/// Lọc theo cột, sắp xếp và phân trang ngay trong CSDL cho các danh sách dài (lịch sử, sổ sách).
/// Cột được đánh số theo vị trí trong bảng trên màn hình; cột không khai báo thì không sắp xếp / lọc được.
/// Tham số URL: sort, dir=desc, f0, f1…, page, all=1 (lấy mọi dòng để in hoặc xuất Excel).
/// </summary>
public sealed class ServerGrid<T> where T : class
{
    /// <summary>Số dòng tối đa của một lần in / xuất</summary>
    public const int MaxRows = 10000;

    private sealed record Column(Func<string, Expression?>? Filter, Func<IQueryable<T>, bool, IOrderedQueryable<T>> Sort);

    private readonly string _name;
    private Func<IOrderedQueryable<T>, IOrderedQueryable<T>> _tieBreak = q => q;
    private readonly ParameterExpression _row = Expression.Parameter(typeof(T), "row");
    private readonly Dictionary<int, Column> _columns = new();

    /// <param name="name">Trùng với data-grid của bảng trên màn hình</param>
    public ServerGrid(string name) => _name = name;

    /// <summary>Khóa duy nhất, để thứ tự các dòng ổn định giữa các trang</summary>
    public ServerGrid<T> Key<TKey>(Expression<Func<T, TKey>> key) { _tieBreak = q => q.ThenBy(key); return this; }

    /// <summary>Cột chữ, lọc không phân biệt hoa thường và dấu; nhiều biểu thức thì khớp một trong các biểu thức, sắp xếp theo biểu thức đầu</summary>
    public ServerGrid<T> Text(int column, params Expression<Func<T, string?>>[] values) => Add(column, input =>
    {
        // Từ khóa bỏ dấu ở đây, cột bỏ dấu trong CSDL bằng unaccent
        var pattern = Parameter(Search.Pattern(Plain(input)));
        var unaccent = typeof(NpgsqlFullTextSearchDbFunctionsExtensions).GetMethod(nameof(NpgsqlFullTextSearchDbFunctionsExtensions.Unaccent),
            new[] { typeof(DbFunctions), typeof(string) })!;
        var like = typeof(NpgsqlDbFunctionsExtensions).GetMethod(nameof(NpgsqlDbFunctionsExtensions.ILike),
            new[] { typeof(DbFunctions), typeof(string), typeof(string), typeof(string) })!;
        var functions = Expression.Constant(EF.Functions);
        return values.Select(v => (Expression)Expression.Call(like, functions, Expression.Call(unaccent, functions, Body(v)), pattern, Expression.Constant("\\")))
            .Aggregate(Expression.OrElse);
    }, values[0]);

    public ServerGrid<T> Number(int column, Expression<Func<T, decimal>> value) => Add(column, input =>
    {
        var (op, text) = Operator(input);
        // Cách viết trên màn hình: dấu chấm phân nghìn, dấu phẩy thập phân
        text = text.Replace(".", "").Replace(" ", "").Replace(',', '.').TrimEnd('%');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)) return Expression.Constant(false);
        var left = Body(value);
        return Expression.MakeBinary(op ?? ExpressionType.Equal, left, Parameter(number));
    }, value);

    /// <summary>Ngày: dd/MM/yyyy, MM/yyyy hoặc yyyy; có thể đặt &gt;, &gt;=, &lt;, &lt;= phía trước</summary>
    public ServerGrid<T> Date(int column, Expression<Func<T, DateTime?>> value) => Add(column, input =>
    {
        var (op, text) = Operator(input);
        DateTime from, to;
        var vi = CultureInfo.InvariantCulture;
        if (DateTime.TryParseExact(text, "d/M/yyyy", vi, DateTimeStyles.None, out from)) to = from.AddDays(1);
        else if (DateTime.TryParseExact(text, "M/yyyy", vi, DateTimeStyles.None, out from)) to = from.AddMonths(1);
        else if (DateTime.TryParseExact(text, "yyyy", vi, DateTimeStyles.None, out from)) to = from.AddYears(1);
        else return Expression.Constant(false);

        var body = Body(value);
        Expression Compare(ExpressionType type, DateTime d) => Expression.MakeBinary(type, body, Expression.Convert(Parameter(d), typeof(DateTime?)));
        return op switch
        {
            ExpressionType.GreaterThan => Compare(ExpressionType.GreaterThanOrEqual, to),
            ExpressionType.GreaterThanOrEqual => Compare(ExpressionType.GreaterThanOrEqual, from),
            ExpressionType.LessThan => Compare(ExpressionType.LessThan, from),
            ExpressionType.LessThanOrEqual => Compare(ExpressionType.LessThan, to),
            _ => Expression.AndAlso(Compare(ExpressionType.GreaterThanOrEqual, from), Compare(ExpressionType.LessThan, to))
        };
    }, value);

    /// <summary>Cột danh mục: gõ một phần tên hiển thị (không phân biệt dấu)</summary>
    public ServerGrid<T> Enum<TEnum>(int column, Expression<Func<T, TEnum>> value) where TEnum : struct, System.Enum => Add(column, input =>
    {
        var wanted = Plain(input);
        var matches = System.Enum.GetValues<TEnum>().Where(v => Plain(v.GetDisplayName()).Contains(wanted)).ToList();
        if (matches.Count == 0) return Expression.Constant(false);
        var body = Body(value);
        return matches.Select(m => (Expression)Expression.Equal(body, Parameter(m))).Aggregate(Expression.OrElse);
    }, value);

    /// <summary>Cột chỉ sắp xếp, không lọc</summary>
    public ServerGrid<T> SortOnly<TValue>(int column, Expression<Func<T, TValue>> value) => Add(column, null, value);

    /// <summary>Áp điều kiện lọc theo cột. Tách riêng để tính được dòng tổng cộng trên đúng tập dòng đang lọc.</summary>
    public IQueryable<T> Filter(IQueryable<T> query, HttpRequest request)
    {
        foreach (var (index, column) in _columns)
        {
            var input = request.Query["f" + index].ToString().Trim();
            if (input.Length == 0 || column.Filter == null) continue;
            query = query.Where(Expression.Lambda<Func<T, bool>>(column.Filter(input)!, _row));
        }
        return query;
    }

    /// <summary>Sắp xếp và cắt trang một truy vấn đã qua <see cref="Filter"/></summary>
    public async Task<PagedList<T>> PageAsync(IQueryable<T> filtered, HttpContext http, int defaultSize,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultOrder)
    {
        var request = http.Request.Query;
        var all = request["all"] == "1";
        var size = all ? MaxRows
            : await http.RequestServices.GetRequiredService<PreferenceService>().PageSizeAsync(http.User.GetUserId(), _name, defaultSize);
        var page = all || !int.TryParse(request["page"], out var p) ? 1 : Math.Max(1, p);

        int? sort = int.TryParse(request["sort"], out var s) && _columns.ContainsKey(s) ? s : null;
        var descending = sort != null && request["dir"] == "desc";
        var ordered = sort != null ? _columns[sort.Value].Sort(filtered, descending) : defaultOrder(filtered);

        var total = await filtered.CountAsync();
        var items = await _tieBreak(ordered).Skip((page - 1) * size).Take(size).ToListAsync();
        var result = new PagedList<T>(items, total, page, size);
        http.Items[GridState.Key(_name)] = new GridState(page, result.TotalPages, total, size, _columns.Keys.Order().ToArray(),
            sort, descending, all && total > MaxRows);
        return result;
    }

    public Task<PagedList<T>> ApplyAsync(IQueryable<T> query, HttpContext http, int defaultSize,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultOrder) => PageAsync(Filter(query, http.Request), http, defaultSize, defaultOrder);

    private ServerGrid<T> Add<TValue>(int column, Func<string, Expression?>? filter, Expression<Func<T, TValue>> sort)
    {
        _columns.Add(column, new Column(filter, (q, descending) => descending ? q.OrderByDescending(sort) : q.OrderBy(sort)));
        return this;
    }

    private static (ExpressionType? Op, string Text) Operator(string input)
    {
        foreach (var (symbol, type) in new[] { (">=", ExpressionType.GreaterThanOrEqual), ("<=", ExpressionType.LessThanOrEqual),
                     (">", ExpressionType.GreaterThan), ("<", ExpressionType.LessThan), ("=", ExpressionType.Equal) })
            if (input.StartsWith(symbol)) return (type, input[symbol.Length..].Trim());
        return (null, input);
    }

    private static string Plain(string text) => new string(text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();

    /// <summary>Thân biểu thức của một cột, viết lại theo cùng một tham số dòng để ghép được với nhau</summary>
    private Expression Body(LambdaExpression lambda) => new Rebind(lambda.Parameters[0], _row).Visit(lambda.Body);

    // Giá trị người dùng nhập đi vào câu lệnh dưới dạng tham số, không phải hằng số
    private sealed record Box<TValue>(TValue Value);
    private static Expression Parameter<TValue>(TValue value) =>
        Expression.Property(Expression.Constant(new Box<TValue>(value)), nameof(Box<TValue>.Value));

    private sealed class Rebind(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}

/// <summary>Gắn thông tin phân trang của máy chủ vào bảng có data-grid tương ứng</summary>
[HtmlTargetElement("table", Attributes = "data-grid")]
public class ServerGridTagHelper : TagHelper
{
    [HtmlAttributeNotBound, Microsoft.AspNetCore.Mvc.ViewFeatures.ViewContext]
    public Microsoft.AspNetCore.Mvc.Rendering.ViewContext ViewContext { get; set; } = null!;


    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var grid = context.AllAttributes["data-grid"].Value?.ToString() ?? "";
        if (ViewContext.HttpContext.Items[GridState.Key(grid)] is not GridState s) return;
        output.Attributes.SetAttribute("data-grid-server", $"{s.Page},{s.TotalPages},{s.Total}");
        output.Attributes.SetAttribute("data-grid-size", s.Size);
        output.Attributes.SetAttribute("data-grid-cols", string.Join(",", s.Columns));
        if (s.SortColumn != null) output.Attributes.SetAttribute("data-grid-sort", $"{s.SortColumn},{(s.Descending ? "desc" : "asc")}");
        if (s.Truncated) output.Attributes.SetAttribute("data-grid-truncated", ServerGrid<object>.MaxRows);
    }
}
