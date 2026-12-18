using PMS.Domain.Common;

namespace PMS.Application.UnitTests.Domain;

/// <summary>EAN-13 check digits, and the shape of the tenant's internal barcodes (prefix 200).</summary>
public class Ean13Tests
{
    [Theory]
    [InlineData("400638133393", 1)]   // 4006381333931, a well-known retail example
    [InlineData("622123456789", 1)]   // an Egyptian (622) code
    [InlineData("978020137962", 4)]   // ISBN-13 9780201379624
    [InlineData("200000000001", 5)]
    public void CheckDigit_MatchesTheStandard(string twelve, int expected)
        => Assert.Equal(expected, Ean13.CheckDigit(twelve));

    [Theory]
    [InlineData("4006381333931", true)]
    [InlineData("4006381333932", false)]
    [InlineData("400638133393", false)]
    [InlineData("40063813339A1", false)]
    [InlineData(null, false)]
    public void IsValid_ChecksLengthDigitsAndCheckDigit(string? code, bool expected)
        => Assert.Equal(expected, Ean13.IsValid(code));

    [Fact]
    public void Internal_IsPrefix200_ZeroPadded_WithACorrectCheckDigit()
    {
        Assert.Equal("2000000000015", Ean13.Internal(1));
        var last = Ean13.Internal(Ean13.MaxInternalSequence);
        Assert.StartsWith("200999999999", last);
        Assert.True(Ean13.IsValid(last));
        Assert.All(new long[] { 1, 42, 123_456_789 }, n => Assert.True(Ean13.IsValid(Ean13.Internal(n))));
    }

    [Fact]
    public void Internal_RefusesASequenceOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Ean13.Internal(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ean13.Internal(Ean13.MaxInternalSequence + 1));
    }
}
