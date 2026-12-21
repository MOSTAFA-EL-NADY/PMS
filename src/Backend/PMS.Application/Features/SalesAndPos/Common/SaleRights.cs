using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>
/// What one user may do at the till, beyond being let in: give manual discounts
/// (<c>pos.discount.manual</c>), above the tenant's limit (<c>pos.discount.unlimited</c>), and
/// at which branch (<see cref="StoreBinding"/>). Checkout refuses what isn't allowed; an offline sale
/// is recorded anyway and flagged for review (decision 8, docs/rbac-plan.md).
/// </summary>
internal sealed record SaleRights(bool CanSell, bool CanDiscount, bool UnlimitedDiscount, Guid? BoundStoreId)
{
    public static SaleRights Of(IReadOnlySet<string> permissions, Guid? boundStoreId) => new(
        permissions.Contains(Permissions.Pos.Sell),
        permissions.Contains(Permissions.Pos.DiscountManual),
        permissions.Contains(Permissions.Pos.DiscountUnlimited),
        boundStoreId);

    public static SaleRights Of(CurrentUserAccess access) => Of(access.Permissions, access.BoundStoreId);

    /// <summary>Checkout: a cashier tied to another branch is refused (403 <c>AUTH.STORE_NOT_ALLOWED</c>).</summary>
    public void EnsureStore(Guid storeId)
    {
        if (!StoreBinding.MaySellAt(BoundStoreId, storeId))
            throw new ForbiddenException(ErrorCodes.Auth.StoreNotAllowed,
                "This user sells at their own branch only.", ("storeId", storeId));
    }

    /// <summary>Checkout: typing a discount needs <c>pos.discount.manual</c> (403 <c>AUTH.FORBIDDEN</c>).</summary>
    public void EnsureMayDiscount(bool hasManualDiscount)
    {
        if (hasManualDiscount && !CanDiscount)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden,
                $"Missing permission '{Permissions.Pos.DiscountManual}'.", ("permission", Permissions.Pos.DiscountManual));
    }

    /// <summary>Checkout: a manual discount above the limit, without <c>pos.discount.unlimited</c>, is refused (400 <c>DISCOUNT.ABOVE_LIMIT</c>).</summary>
    public void EnsureWithinLimit(PricedSale sale, decimal maxPercent)
    {
        if (!UnlimitedDiscount) ManualDiscountLimit.Ensure(sale, maxPercent);
    }

    /// <summary>An offline sale: what its cashier wasn't allowed to do (<see cref="SaleReviewReasons"/>), empty when all was fine.</summary>
    public List<string> ReviewReasons(Guid storeId, PricedSale sale, decimal maxPercent)
    {
        var reasons = new List<string>();
        if (!CanSell) reasons.Add(SaleReviewReasons.CannotSell);
        if (!StoreBinding.MaySellAt(BoundStoreId, storeId)) reasons.Add(SaleReviewReasons.StoreNotAllowed);
        if (ManualDiscountLimit.HasManual(sale))
        {
            if (!CanDiscount) reasons.Add(SaleReviewReasons.DiscountNotAllowed);
            else if (!UnlimitedDiscount && !ManualDiscountLimit.IsWithin(sale, maxPercent)) reasons.Add(SaleReviewReasons.DiscountAboveLimit);
        }
        return reasons;
    }
}

internal static class PosSettingsQueries
{
    /// <summary>The current tenant's till rules, or the defaults if never saved.</summary>
    public static async Task<PosSettings> GetRulesAsync(this IQueryable<PosSettings> settings, CancellationToken ct)
        => await settings.FirstOrDefaultAsync(ct) ?? PosSettings.Defaults();

    public static PosSettingsDto ToDto(this PosSettings s) => new()
    {
        MaxManualDiscountPercent = s.MaxManualDiscountPercent,
        CardEnabled = s.CardEnabled,
        WalletEnabled = s.WalletEnabled,
    };

    /// <summary>Online: money taken a way the business turned off is refused (400 <c>PAYMENT.METHOD_DISABLED</c>).</summary>
    public static void EnsureAccepts(this PosSettings s, PaymentMethod method)
    {
        if (!s.Accepts(method))
            throw new BusinessRuleException(ErrorCodes.Payment.MethodDisabled,
                $"Payment method '{PaymentMethodCodes.ToCode(method)}' is turned off.", ("method", PaymentMethodCodes.ToCode(method)));
    }
}
