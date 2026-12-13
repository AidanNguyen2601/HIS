using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

/// <summary>Đọc bảng tính .xlsx (trang đầu tiên) hoặc .csv thành các dòng chữ</summary>
public static class SheetReader
{
    public const long MaxBytes = 5 * 1024 * 1024;
    private const long MaxUnzipped = 60 * 1024 * 1024;
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public static List<string[]> Read(Stream stream, string fileName) =>
        fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) ? Xlsx(stream) : Csv(new StreamReader(stream, Encoding.UTF8).ReadToEnd());

    public static List<string[]> Csv(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        // Excel tiếng Việt thường lưu CSV bằng dấu ";"
        var first = text.Split('\n').FirstOrDefault() ?? "";
        var separator = first.Count(c => c == ';') > first.Count(c => c == ',') ? ';' : ',';
        void EndCell() { row.Add(cell.ToString().Trim()); cell.Clear(); }
        void EndRow() { EndCell(); if (row.Any(c => c.Length > 0)) rows.Add(row.ToArray()); row.Clear(); }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == separator) EndCell();
            else if (c == '\n') EndRow();
            else if (c != '\r' && c != '﻿') cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) EndRow();
        return rows;
    }

    private static List<string[]> Xlsx(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        if (zip.Entries.Sum(e => e.Length) > MaxUnzipped) throw new BusinessException(L("Tệp quá lớn."));
        XDocument? Load(string name)
        {
            var entry = zip.GetEntry(name);
            if (entry == null) return null;
            using var s = entry.Open();
            return XDocument.Load(s);
        }
        var shared = Load("xl/sharedStrings.xml")?.Root!.Elements(Ns + "si")
            .Select(si => string.Concat(si.Descendants(Ns + "t").Select(t => t.Value))).ToList() ?? new List<string>();
        var sheetName = zip.Entries.Select(e => e.FullName).Where(n => n.StartsWith("xl/worksheets/sheet") && n.EndsWith(".xml"))
            .OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault() ?? throw new BusinessException(L("Tệp Excel không có trang tính."));
        var rows = new List<string[]>();
        foreach (var r in Load(sheetName)!.Descendants(Ns + "row"))
        {
            var cells = new List<string>();
            foreach (var c in r.Elements(Ns + "c"))
            {
                // Ô trống bị bỏ qua trong tệp: đặt đúng cột theo địa chỉ ô (A1, B1…)
                var reference = (string?)c.Attribute("r") ?? "";
                var column = reference.TakeWhile(char.IsLetter).Aggregate(0, (n, ch) => n * 26 + (ch - 'A' + 1)) - 1;
                if (column > 200) continue;
                while (cells.Count < column) cells.Add("");
                var type = (string?)c.Attribute("t");
                var value = type == "inlineStr" ? string.Concat(c.Descendants(Ns + "t").Select(t => t.Value)) : (string?)c.Element(Ns + "v") ?? "";
                if (type == "s" && int.TryParse(value, out var index) && index < shared.Count) value = shared[index];
                cells.Add(value.Trim());
            }
            if (cells.Any(c => c.Length > 0)) rows.Add(cells.ToArray());
        }
        return rows;
    }
}

public record ImportRow(int Line, string Code, string Name, string Action, string? Error);
public record ImportPreview(CatalogKind Kind, List<ImportRow> Rows)
{
    public int Added => Rows.Count(r => r.Error == null && r.Action == "add");
    public int Updated => Rows.Count(r => r.Error == null && r.Action == "update");
    public int Errors => Rows.Count(r => r.Error != null);
}

public class CatalogImportService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public CatalogImportService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    /// <summary>Tiêu đề cột của tệp mẫu (không dịch: là hợp đồng dữ liệu)</summary>
    public static string[] Columns(CatalogKind kind) => kind switch
    {
        CatalogKind.Service => new[] { "code", "name", "group", "unit", "bhyt_price", "fee_price", "bhyt", "department_code", "effective_date" },
        CatalogKind.Drug => new[] { "code", "name", "ingredient", "strength", "unit", "route", "registration_no", "manufacturer", "price", "bhyt", "bhyt_rate", "min_stock", "is_supply", "controlled", "effective_date" },
        CatalogKind.Icd10 => new[] { "code", "name", "chapter" },
        _ => new[] { "code", "name" }
    };

    public async Task<ImportPreview> ProcessAsync(CatalogKind kind, List<string[]> sheet, bool apply)
    {
        if (sheet.Count < 2) throw new BusinessException(L("Tệp không có dữ liệu. Dòng đầu là tiêu đề cột như tệp mẫu."));
        if (sheet.Count > 50_001) throw new BusinessException(L("Mỗi lần nạp tối đa 50.000 dòng."));
        var header = sheet[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var missing = new[] { "code", "name" }.Where(c => !header.Contains(c)).ToList();
        if (missing.Count > 0) throw new BusinessException(L("Thiếu cột: {0}.", string.Join(", ", missing)));

        var rows = new List<ImportRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var services = kind == CatalogKind.Service ? await _db.Services.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase) : new();
        var drugs = kind == CatalogKind.Drug ? await _db.Drugs.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase) : new();
        var icds = kind == CatalogKind.Icd10 ? await _db.Icds.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase) : new();
        var procedures = kind == CatalogKind.Icd9 ? await _db.ProcedureCodes.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase) : new();
        var departments = await _db.Departments.ToDictionaryAsync(d => d.Code, d => d.Id, StringComparer.OrdinalIgnoreCase);

        for (var n = 1; n < sheet.Count; n++)
        {
            var cells = sheet[n];
            string Cell(string name) { var i = header.IndexOf(name); return i >= 0 && i < cells.Length ? cells[i].Trim() : ""; }
            var code = Cell("code"); var name = Cell("name");
            var errors = new List<string>();
            decimal Money(string column, decimal fallback)
            {
                var v = Cell(column).Replace(" ", "");
                if (v.Length == 0) return fallback;
                if (decimal.TryParse(v, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var d) && d >= 0 && d <= 1_000_000_000) return d;
                errors.Add(L("Cột {0} không phải số hợp lệ", column));
                return fallback;
            }
            bool Flag(string column, bool fallback) => Cell(column).ToLowerInvariant() switch
            {
                "" => fallback, "1" or "x" or "true" or "có" => true, "0" or "false" or "không" => false,
                var other => Invalid(column, fallback)
            };
            bool Invalid(string column, bool fallback) { errors.Add(L("Cột {0} chỉ nhận 1 hoặc 0", column)); return fallback; }
            void Max(string value, int length, string column) { if (value.Length > length) errors.Add(L("Cột {0} dài quá {1} ký tự", column, length)); }
            DateTime? EffectiveDate()
            {
                var v = Cell("effective_date");
                if (v.Length == 0) return null;
                if (DateTime.TryParseExact(v, new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
                // Ô kiểu ngày trong Excel lưu số ngày kể từ 1899-12-30
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 30000 and < 80000) return DateTime.FromOADate(serial).Date;
                errors.Add(L("Ngày hiệu lực không đúng dạng dd/MM/yyyy"));
                return null;
            }

            if (code.Length == 0) errors.Add(L("Thiếu mã"));
            if (name.Length == 0) errors.Add(L("Thiếu tên"));
            if (!seen.Add(code) && code.Length > 0) errors.Add(L("Trùng mã trong tệp"));
            Max(code, kind is CatalogKind.Icd10 or CatalogKind.Icd9 ? 10 : 50, "code");
            Max(name, kind == CatalogKind.Drug ? 200 : 300, "name");
            var exists = false;
            Action? save = null;

            switch (kind)
            {
                case CatalogKind.Service:
                {
                    exists = services.TryGetValue(code, out var s);
                    var target = s ?? new ServiceItem { Code = code };
                    var group = target.Group;
                    var g = Cell("group");
                    if (g.Length > 0 && (!int.TryParse(g, out var gv) || !Enum.IsDefined((ServiceGroup)gv))) errors.Add(L("Nhóm dịch vụ phải là mã MA_NHOM (1, 2, 3, 8, 12, 13, 15)"));
                    else if (g.Length > 0) group = (ServiceGroup)int.Parse(g);
                    else if (!exists) errors.Add(L("Dịch vụ mới phải có cột group"));
                    var unit = Cell("unit"); Max(unit, 30, "unit");
                    int? department = target.DepartmentId;
                    if (Cell("department_code") is { Length: > 0 } dc)
                    {
                        if (departments.TryGetValue(dc, out var id)) department = id; else errors.Add(L("Không có khoa mã {0}", dc));
                    }
                    var bhyt = Money("bhyt_price", target.BhytPrice); var fee = Money("fee_price", target.FeePrice);
                    var covered = Flag("bhyt", target.IsBhyt); var from = EffectiveDate();
                    save = () =>
                    {
                        target.Name = name; target.Group = group; target.IsBhyt = covered; target.DepartmentId = department;
                        if (unit.Length > 0) target.Unit = unit;
                        if (!exists) _db.Services.Add(target);
                        if (from > DateTime.Today)
                        {
                            // Dịch vụ mới chưa tới ngày hiệu lực thì chưa cho chỉ định
                            if (!exists) target.IsActive = false;
                            _db.PriceSchedules.Add(new PriceSchedule { ServiceItem = target, EffectiveFrom = from.Value, BhytPrice = bhyt, FeePrice = fee, CreatedById = _me.Id });
                        }
                        else { target.BhytPrice = bhyt; target.FeePrice = fee; }
                    };
                    break;
                }
                case CatalogKind.Drug:
                {
                    exists = drugs.TryGetValue(code, out var d);
                    var target = d ?? new Drug { Code = code };
                    var ingredient = Cell("ingredient"); Max(ingredient, 200, "ingredient");
                    if (!exists && ingredient.Length == 0) errors.Add(L("Thuốc mới phải có hoạt chất"));
                    var strength = Cell("strength"); Max(strength, 100, "strength");
                    var unit = Cell("unit"); Max(unit, 30, "unit");
                    var route = Cell("route"); Max(route, 50, "route");
                    var reg = Cell("registration_no"); Max(reg, 50, "registration_no");
                    var maker = Cell("manufacturer"); Max(maker, 150, "manufacturer");
                    var price = Money("price", target.Price); var rate = Money("bhyt_rate", target.BhytRatePct); var min = Money("min_stock", target.MinStock);
                    if (rate > 100) errors.Add(L("Cột {0} không phải số hợp lệ", "bhyt_rate"));
                    var covered = Flag("bhyt", target.IsBhyt); var supply = Flag("is_supply", target.IsSupply); var controlled = Flag("controlled", target.IsControlled);
                    var from = EffectiveDate();
                    save = () =>
                    {
                        target.Name = name; target.IsBhyt = covered; target.IsSupply = supply; target.IsControlled = controlled; target.BhytRatePct = rate; target.MinStock = min;
                        if (ingredient.Length > 0) target.ActiveIngredient = ingredient;
                        if (strength.Length > 0) target.Strength = strength;
                        if (unit.Length > 0) target.Unit = unit;
                        if (route.Length > 0) target.Route = route;
                        if (reg.Length > 0) target.RegistrationNo = reg;
                        if (maker.Length > 0) target.Manufacturer = maker;
                        if (!exists) _db.Drugs.Add(target);
                        if (from > DateTime.Today)
                        {
                            if (!exists) target.IsActive = false;
                            _db.PriceSchedules.Add(new PriceSchedule { Drug = target, EffectiveFrom = from.Value, BhytPrice = price, CreatedById = _me.Id });
                        }
                        else target.Price = price;
                    };
                    break;
                }
                case CatalogKind.Icd10:
                {
                    exists = icds.TryGetValue(code, out var i);
                    var target = i ?? new Icd10 { Code = code };
                    var chapter = Cell("chapter"); Max(chapter, 100, "chapter");
                    save = () => { target.Name = name; if (chapter.Length > 0) target.Chapter = chapter; if (!exists) _db.Icds.Add(target); };
                    break;
                }
                default:
                {
                    exists = procedures.TryGetValue(code, out var p);
                    var target = p ?? new ProcedureCode { Code = code };
                    save = () => { target.Name = name; if (!exists) _db.ProcedureCodes.Add(target); };
                    break;
                }
            }
            var error = errors.Count > 0 ? string.Join("; ", errors) : null;
            rows.Add(new ImportRow(n + 1, code, name, exists ? "update" : "add", error));
            if (apply && error == null) save!();
        }

        var preview = new ImportPreview(kind, rows);
        if (apply)
        {
            // Nạp nguyên tệp hoặc không nạp gì: danh mục giá lệch một nửa còn tệ hơn chưa nạp
            if (preview.Errors > 0) throw new BusinessException(L("Tệp còn {0} dòng lỗi nên chưa nạp gì.", preview.Errors));
            await _db.SaveChangesAsync();
            await _audit.LogAsync("Nạp danh mục", kind.ToString(), null, null, $"Thêm {preview.Added}, sửa {preview.Updated}");
        }
        return preview;
    }

    /// <summary>Ghi vào danh mục các giá đã tới ngày hiệu lực</summary>
    public static async Task<int> ApplyDuePricesAsync(HisDbContext db, DateTime today)
    {
        var due = await db.PriceSchedules.Include(p => p.ServiceItem).Include(p => p.Drug)
            .Where(p => p.AppliedAt == null && p.EffectiveFrom <= today).OrderBy(p => p.EffectiveFrom).ThenBy(p => p.Id).ToListAsync();
        foreach (var p in due)
        {
            if (p.ServiceItem != null) { p.ServiceItem.BhytPrice = p.BhytPrice; p.ServiceItem.FeePrice = p.FeePrice; p.ServiceItem.IsActive = true; }
            if (p.Drug != null) { p.Drug.Price = p.BhytPrice; p.Drug.IsActive = true; }
            p.AppliedAt = DateTime.Now;
        }
        if (due.Count > 0) await db.SaveChangesAsync();
        return due.Count;
    }
}

/// <summary>Kiểm tra mỗi giờ để áp giá tới ngày hiệu lực</summary>
public class PriceScheduleWorker : BackgroundService
{
    private readonly IServiceProvider _root;
    private readonly ILogger<PriceScheduleWorker> _logger;
    public PriceScheduleWorker(IServiceProvider root, ILogger<PriceScheduleWorker> logger) { _root = root; _logger = logger; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = _root.CreateScope();
                var n = await CatalogImportService.ApplyDuePricesAsync(scope.ServiceProvider.GetRequiredService<HisDbContext>(), DateTime.Today);
                if (n > 0) _logger.LogInformation("Đã áp {Count} giá mới theo ngày hiệu lực", n);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { _logger.LogError(ex, "Không áp được giá theo ngày hiệu lực"); }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
