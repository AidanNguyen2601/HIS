using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Xunit;

namespace HIS.Tests;

public class EthnicGroupsTests
{
    [Fact]
    public void ListHasUniqueCodesAndRecognisesEveryName()
    {
        Assert.Equal(55, EthnicGroups.All.Count);
        Assert.Equal(55, EthnicGroups.All.Select(x => x.Code).Distinct().Count());
        Assert.All(EthnicGroups.All, x => Assert.Equal(x.Code, EthnicGroups.CodeOf(x.Name)));
    }

    [Theory]
    [InlineData("kinh", "01")]
    [InlineData("  Tay ", "02")]
    [InlineData("Khmer", "05")]
    [InlineData("H'Mông", "08")]
    [InlineData("Ê Đê", "12")]
    [InlineData("Rơ Măm", "54")]
    public void TypedVariantsAreRecognised(string typed, string code) => Assert.Equal(code, EthnicGroups.CodeOf(typed));

    [Theory]
    [InlineData("Kinh", "000", "01", false)]
    [InlineData("Thái", "000", "03", false)]
    [InlineData("Người nước ngoài", "304", "55", false)]
    [InlineData("Kinh", "304", "55", false)]      // quốc tịch khác Việt Nam
    [InlineData("Người nước ngoài", "000", "55", true)]
    [InlineData("Không rõ", "000", "", true)]
    [InlineData("Kinh", "VN", "", true)]
    public void XmlValuesComeFromThePatient(string ethnicity, string nationality, string code, bool blocked)
    {
        var result = EthnicGroups.ForXml(new Patient { Ethnicity = ethnicity, Nationality = nationality });
        Assert.Equal(blocked, result.Problem != null);
        Assert.Equal(code, result.Ethnicity);
    }
}
