using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.InventoryControl.GetInventoryOverview;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Inventory;

/// <summary>The overview's store filter and its sales window.</summary>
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

    [Fact]
    public void SlowMovers_LookBackAMonth() => Assert.Equal(30, InventoryOverviewRules.SalesWindowDays);
}
