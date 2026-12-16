using PMS.Application.Features.InventoryControl.GetInventory;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Inventory;

/// <summary>The inventory list's store filter: left out = every store; set, it must be a real id.</summary>
public class InventoryQueryValidationTests
{
    private readonly GetInventoryQueryValidator _validator = new();

    [Fact]
    public void NoStore_IsValid() => Assert.True(_validator.Validate(new GetInventoryQuery()).IsValid);

    [Fact]
    public void AStore_IsValid() => Assert.True(_validator.Validate(new GetInventoryQuery(StoreId: Guid.NewGuid())).IsValid);

    [Fact]
    public void AnEmptyStoreId_IsInvalid()
    {
        var result = _validator.Validate(new GetInventoryQuery(Status: "low", StoreId: Guid.Empty));
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(GetInventoryQuery.StoreId), error.PropertyName);
        Assert.Equal(ErrorCodes.Validation.Invalid, error.ErrorCode);
    }
}
