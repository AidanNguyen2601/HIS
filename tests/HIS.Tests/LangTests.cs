using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Text.Json;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using Xunit;

namespace HIS.Tests;

public class LangTests
{
    private static readonly Dictionary<string, string> English = Load();

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(Lang).Assembly.GetManifestResourceStream("HIS.Web.Localization.en.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    private static string WebDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "HIS.Web"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "HIS.Web");
    }

    /// <summary>Mọi chuỗi giao diện viết trực tiếp trong L("...") phải có bản tiếng Anh</summary>
    [Fact]
    public void Every_literal_has_an_English_translation()
    {
        var missing = Directory.GetFiles(WebDirectory(), "*.cs*", SearchOption.AllDirectories)
            .Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj|Migrations)[\\/]"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "(?<![A-Za-z0-9_])L\\(\"((?:\\\\.|[^\"\\\\])*)\""))
            .Select(m => Regex.Unescape(m.Groups[1].Value))
            .Where(key => !English.ContainsKey(key))
            .Distinct().ToList();
        Assert.True(missing.Count == 0, "Thiếu trong Localization/en.json:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Every_display_name_and_validation_message_has_an_English_translation()
    {
        var missing = typeof(Lang).Assembly.GetTypes()
            .SelectMany(t => t.GetMembers().SelectMany(m => m.GetCustomAttributes()))
            .SelectMany(a => new[] { (a as DisplayAttribute)?.Name, (a as ValidationAttribute)?.ErrorMessage })
            .Where(s => s != null && !English.ContainsKey(s))
            .Distinct().ToList();
        Assert.True(missing.Count == 0, "Thiếu trong Localization/en.json:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Translations_keep_the_same_placeholders()
    {
        static string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d+(:[^}]*)?\}").Select(m => m.Value).Order());
        Assert.All(English, p => Assert.Equal(Holes(p.Key), Holes(p.Value)));
    }

    [Fact]
    public void Language_follows_the_UI_culture_and_saved_data_stays_Vietnamese()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            Assert.Equal("Male", Gender.Male.GetDisplayName());
            Assert.Equal("Nam", Gender.Male.GetVietnameseName());
            Assert.Equal("Doctor", AppRoles.DisplayName(AppRoles.Doctor));
            Assert.Equal("Bác sĩ", AppRoles.VietnameseName(AppRoles.Doctor));

            Lang.UseVietnamese();
            Assert.Equal("Nam", Gender.Male.GetDisplayName());
        }
        finally { CultureInfo.CurrentUICulture = before; }
    }
}
