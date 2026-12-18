using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.InventoryControl.GetInventoryOverview;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Inventory;

/// <summary>The overview's store filter and its days-of-cover arithmetic.</summary>
public class InventoryOverviewTests
{
    private readonly GetInventoryOverviewQueryValidator _validator = new();

    [Fact]
    public void NoStore_IsValid() => Assert.True(_validator.Validate(new GetInventoryOverviewQuery()).IsValid);

    [Fact]
    public void AStore_IsValid() => Assert.True(_validator.Validate(new GetInventoryOverviewQuery(Guid.NewGuid())).IsValid);

    [Fact]
    public void AnEmptyStoreId_IsInvalid()
    {
        var error = Assert.Single(_validator.Validate(new GetInventoryOverviewQuery(Guid.Empty)).Errors);
        Assert.Equal(nameof(GetInventoryOverviewQuery.StoreId), error.PropertyName);
        Assert.Equal(ErrorCodes.Validation.Invalid, error.ErrorCode);
    }

    [Theory]
    [InlineData(1, 9, 3.33)]    // 9 a month = 0.3 a day → 3.33 days
    [InlineData(2, 8, 7.5)]
    [InlineData(0, 5, 0)]
    [InlineData(-3, 5, 0)]      // a negative balance lasts no days
    [InlineData(30, 30, 30)]
    public void DaysOfCover_IsOnHandOverTheDailyRate(int onHand, int net, decimal expected)
        => Assert.Equal(expected, InventoryOverviewRules.DaysOfCover(onHand, net));

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]            // more returned than sold
    public void DaysOfCover_IsUnknownWithoutSales(int net) => Assert.Null(InventoryOverviewRules.DaysOfCover(5, net));

    [Fact]
    public void UnitsPerDay_SpreadsTheWindow()
    {
        Assert.Equal(0.3m, InventoryOverviewRules.UnitsPerDay(9));
        Assert.Equal(0m, InventoryOverviewRules.UnitsPerDay(-2));
    }

    [Fact]
    public void RunningOut_IsAWeekOutOfAMonth()
    {
        // Mirrored in the frontend's INVENTORY_OVERVIEW: change both together.
        Assert.Equal(30, InventoryOverviewRules.SalesWindowDays);
        Assert.Equal(7, InventoryOverviewRules.RunningOutDays);
    }
}
