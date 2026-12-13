using HIS.Web.Services;
using Xunit;

namespace HIS.Tests;

public class Bieu14Tests
{
    private static IEnumerable<string> Codes3(Bieu14Group item) =>
        from letter in Enumerable.Range('A', 26)
        from number in Enumerable.Range(0, 100)
        let code = $"{(char)letter}{number:00}"
        where item.Contains(code)
        select code;

    [Fact]
    public void Disease_group_list_is_complete_and_each_group_stays_inside_its_chapter()
    {
        Assert.Equal(Enumerable.Range(1, 21).Select(n => $"C{n:00}"), Bieu14.Groups.Where(g => g.IsChapter).Select(g => g.Code));
        Assert.Equal(Enumerable.Range(1, 312).Select(n => $"{n:000}"), Bieu14.Groups.Where(g => !g.IsChapter).Select(g => g.Code));
        var problems = new List<string>();
        Bieu14Group chapter = Bieu14.Groups[0];
        var owner = new Dictionary<string, string>();
        foreach (var group in Bieu14.Groups)
        {
            if (group.IsChapter) { chapter = group; continue; }
            var codes = Codes3(group).ToList();
            if (codes.Count == 0) problems.Add($"{group.Code}: không có mã");
            var outside = codes.Where(c => !chapter.Contains(c)).ToList();
            if (outside.Count > 0) problems.Add($"{group.Code} ngoài {chapter.Code}: {string.Join(' ', outside.Take(5))}");
            foreach (var code in codes)
                if (!owner.TryAdd(code, group.Code)) problems.Add($"{code}: {owner[code]} và {group.Code}");
        }
        // Hai chỗ chồng mã có sẵn trong phụ lục gốc; khác đi là dữ liệu bị sai
        Assert.Equal(new[] { "A49: 018 và 019", "H54: 138 và 139" }, problems);
    }

    [Fact]
    public void Cases_are_counted_in_their_group_chapter_and_total()
    {
        var (rows, total, unclassified) = Bieu14.Build(new[]
        {
            new Bieu14Case("J18.9", Inpatient: false, Female: true, Age: 3, Died: false, SeriousDischarge: false, DiedOnTheWay: false, HasDeathNotice: false),
            new Bieu14Case("J18", Inpatient: true, Female: false, Age: 70, Died: true, SeriousDischarge: false, DiedOnTheWay: false, HasDeathNotice: true),
            new Bieu14Case(null, Inpatient: true, Female: false, Age: 8, Died: false, SeriousDischarge: false, DiedOnTheWay: false, HasDeathNotice: false)
        });
        foreach (var row in new[] { rows.Single(r => r.Group.Code == "169"), rows.Single(r => r.Group.Code == "C10") })
            Assert.Equal(new[] { 1, 1, 1, 1, 0, 1, 0, 1 }, new[] { row[4], row[5], row[6], row[10], row[11], row[14], row[16], row[20] });
        Assert.Equal((1, 2, 1, 1), (total[4], total[10], total[16], total[14]));
        Assert.Equal((1, 1), (unclassified[10], unclassified[16]));
    }

    [Fact]
    public void Sick_leave_counts_both_ends() =>
        Assert.Equal(3, ClinicalFormService.LeaveDays(new Dictionary<string, string> { ["from"] = "2026-12-30", ["to"] = "2027-01-01" }));
}
