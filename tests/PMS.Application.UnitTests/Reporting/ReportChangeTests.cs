using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.UnitTests.Reporting;

/// <summary>Percent changes, shares and the product list's all-stores status — computed on the server only.</summary>
public class ReportChangeTests
{
    [Theory]
    [InlineData(150, 100, 50)]
    [InlineData(50, 100, -50)]
    [InlineData(-150, 300, -150)]
    [InlineData(100, -50, 300)]       // against a negative base, up is still positive
    [InlineData(1, 3, -66.6667)]      // four decimals, as the screen rounds them itself
    public void PercentChange_IsRelativeToThePreviousValue(double current, double previous, double expected)
        => Assert.Equal((decimal)expected, ReportMath.PercentChange((decimal)current, (decimal)previous));

    [Fact]
    public void PercentChange_FromZero_IsNull() => Assert.Null(ReportMath.PercentChange(500m, 0m));

    [Theory]
    [InlineData(25, 100, 25)]
    [InlineData(1, 3, 33.3333)]
    [InlineData(10, 0, 0)]
    [InlineData(-5, 100, 0)]          // a method that only refunded has no share
    public void SharePercent_IsAPartOfTheWhole(double part, double whole, double expected)
        => Assert.Equal((decimal)expected, ReportMath.SharePercent((decimal)part, (decimal)whole));

    [Theory]
    [InlineData(0, 0, 0, null)]
    [InlineData(2, 0, 0, StockStatusCodes.InStock)]
    [InlineData(2, 1, 0, StockStatusCodes.Low)]
    [InlineData(2, 0, 1, StockStatusCodes.Low)]       // out in one store, stocked in the other
    [InlineData(2, 0, 2, StockStatusCodes.Out)]       // out everywhere
    [InlineData(1, 1, 0, StockStatusCodes.Low)]
    [InlineData(1, 0, 1, StockStatusCodes.Out)]
    public void ForStores_LowIfAnyStoreNeedsStock_OutOnlyWhenEveryStoreIs(int stores, int low, int @out, string? expected)
        => Assert.Equal(expected, StockStatusCodes.ForStores(stores, low, @out));
}
