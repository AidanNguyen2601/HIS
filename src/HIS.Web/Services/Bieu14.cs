using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Một dòng của Biểu 14/BCT: mã (C01..C21 hoặc 001..312), tên và các khoảng mã ICD-10</summary>
public record Bieu14Group(string Code, string Name, string Ranges)
{
    public bool IsChapter => Code.StartsWith('C');

    private readonly (string From, string To)[] _parts = Ranges.Split(',').Select(r => r.Split('-'))
        .Select(p => (p[0], p[^1])).ToArray();

    /// <summary>So theo mã 3 ký tự (A00.1 thuộc A00)</summary>
    public bool Contains(string icd) => icd.Length >= 3 && _parts.Any(p =>
        string.CompareOrdinal(icd[..3], p.From) >= 0 && string.CompareOrdinal(icd[..3], p.To) <= 0);
}

/// <summary>Một lượt khám hoặc đợt điều trị đã kết thúc trong kỳ</summary>
public record Bieu14Case(string? Icd, bool Inpatient, bool Female, int Age, bool Died, bool SeriousDischarge, bool DiedOnTheWay, bool HasDeathNotice);

/// <summary>Số liệu một dòng, đánh số theo cột 4 đến 20 của biểu</summary>
public class Bieu14Row
{
    public const int FirstColumn = 4, LastColumn = 20;
    public Bieu14Row(Bieu14Group group) => Group = group;
    public Bieu14Group Group { get; }
    private readonly int[] _n = new int[LastColumn + 1];
    public int this[int column] => _n[column];
    public bool IsEmpty => _n.All(x => x == 0);

    public void Add(Bieu14Case c)
    {
        var u15 = c.Age < 15; var u5 = c.Age < 5;
        if (!c.Inpatient)
        {
            Count(4, true); Count(5, c.Female); Count(6, u15); Count(7, c.SeriousDischarge);
            Count(8, c.Died && c.DiedOnTheWay); Count(9, c.Died && !c.DiedOnTheWay);
        }
        else
        {
            Count(10, true); Count(11, c.Female);
            Count(12, c.SeriousDischarge); Count(13, c.SeriousDischarge && c.Female);
            Count(14, c.Died); Count(15, c.Died && c.Female);
            Count(16, u15); Count(17, u5); Count(18, c.Died && u15); Count(19, c.Died && u5);
        }
        Count(20, c.Died && c.HasDeathNotice);
    }

    private void Count(int column, bool when) { if (when) _n[column]++; }
}

public static class Bieu14
{
    public const string Source = "Biểu 14/BCT, Phụ lục V, Thông tư 23/2025/TT-BYT";

    public static readonly IReadOnlyList<Bieu14Group> Groups = Load();

    private static List<Bieu14Group> Load()
    {
        using var stream = typeof(Bieu14).Assembly.GetManifestResourceStream("HIS.Web.Data.Reference.bieu14.tsv")!;
        using var reader = new StreamReader(stream);
        var groups = new List<Bieu14Group>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var c = line.Split('\t');
            groups.Add(new Bieu14Group(c[0], c[1], c[2]));
        }
        return groups;
    }

    /// <summary>
    /// Mỗi ca được tính vào đúng một nhóm bệnh (nhóm đầu tiên chứa mã) và vào chương của nhóm đó.
    /// Ca không có mã hoặc mã không thuộc nhóm nào được trả về riêng để tổng số vẫn đối chiếu được.
    /// </summary>
    public static (List<Bieu14Row> Rows, Bieu14Row Total, Bieu14Row Unclassified) Build(IEnumerable<Bieu14Case> cases)
    {
        var rows = Groups.Select(g => new Bieu14Row(g)).ToList();
        var total = new Bieu14Row(new("", "Tổng số", ""));
        var unclassified = new Bieu14Row(new("", "Chưa xếp được nhóm (thiếu hoặc sai mã ICD-10)", ""));
        foreach (var c in cases)
        {
            total.Add(c);
            var icd = c.Icd?.Trim().ToUpperInvariant() ?? "";
            Bieu14Row? chapter = null, group = null;
            foreach (var row in rows)
            {
                if (row.Group.IsChapter) { if (row.Group.Contains(icd)) chapter = row; else if (chapter != null) break; }
                else if (chapter != null && row.Group.Contains(icd)) { group = row; break; }
            }
            if (chapter == null) { unclassified.Add(c); continue; }
            chapter.Add(c);
            group?.Add(c);
        }
        return (rows, total, unclassified);
    }
}
