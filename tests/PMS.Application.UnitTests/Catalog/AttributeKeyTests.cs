using PMS.Application.Features.ProductManagement.Common;

namespace PMS.Application.UnitTests.Catalog;

/// <summary>Attribute keys are user data: they must survive in any script, not just a-z.</summary>
public class AttributeKeyTests
{
    [Theory]
    [InlineData("size", "size")]
    [InlineData("  Size  ", "size")]
    [InlineData("Screen Size", "screensize")]
    [InlineData("color__name", "color_name")]
    [InlineData("a--b", "a-b")]
    [InlineData("مقاس", "مقاس")]
    [InlineData("حجم-الشاشة", "حجم-الشاشة")]
    [InlineData("مُقَاس", "مُقَاس")]           // Arabic diacritics (combining marks) are kept
    [InlineData("Größe", "größe")]
    [InlineData("颜色", "颜色")]
    [InlineData("size٢", "size٢")]           // Arabic-Indic digits are digits too
    [InlineData("!!!", "")]
    public void Normalize_KeepsLettersAndDigitsInAnyScript(string input, string expected)
        => Assert.Equal(expected, AttributeKey.Normalize(input));
}
