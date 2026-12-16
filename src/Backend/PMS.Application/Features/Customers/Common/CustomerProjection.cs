using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.Common;

/// <summary>
/// The one shape of a customer, with its buying activity computed in SQL (no stored counters)
/// and its tier worked out from the tenant's current thresholds — so a rules change shows at once.
/// </summary>
internal static class CustomerProjection
{
    public static IQueryable<CustomerDto> ToDtos(
        this IQueryable<Customer> customers, IQueryable<SalesOrder> orders, LoyaltySettings rules)
    {
        // Captured as parameters, so the tier is a CASE in the same query.
        int silver = rules.SilverThreshold, gold = rules.GoldThreshold, platinum = rules.PlatinumThreshold;
        const string bronzeCode = nameof(CustomerTier.Bronze), silverCode = nameof(CustomerTier.Silver),
            goldCode = nameof(CustomerTier.Gold), platinumCode = nameof(CustomerTier.Platinum);

        return customers.Select(c => new CustomerDto
        {
            Id = c.Id,
            Name = c.Name,
            Phone = c.Phone,
            Email = c.Email,
            Notes = c.Notes,
            IsActive = c.IsActive,
            LoyaltyPoints = c.LoyaltyPoints,
            LifetimePoints = c.LifetimePoints,
            Tier = c.LifetimePoints >= platinum ? platinumCode
                : c.LifetimePoints >= gold ? goldCode
                : c.LifetimePoints >= silver ? silverCode
                : bronzeCode,
            OrderCount = orders.Count(o => o.CustomerId == c.Id && o.Status != OrderStatus.Voided),
            TotalSpent = orders.Where(o => o.CustomerId == c.Id && o.Status != OrderStatus.Voided)
                .Sum(o => (decimal?)(o.TotalAmount - o.RefundedTotal)) ?? 0m,
            LastPurchaseAt = orders.Where(o => o.CustomerId == c.Id && o.Status != OrderStatus.Voided)
                .Max(o => (DateTime?)o.TransactionDateTime),
            CreatedAt = c.CreatedAt
        });
    }

    /// <summary>Customers whose lifetime points put them in <paramref name="tier"/> under <paramref name="rules"/>.</summary>
    public static IQueryable<Customer> WhereTier(this IQueryable<Customer> customers, CustomerTier tier, LoyaltySettings rules)
    {
        int silver = rules.SilverThreshold, gold = rules.GoldThreshold, platinum = rules.PlatinumThreshold;
        return tier switch
        {
            CustomerTier.Platinum => customers.Where(c => c.LifetimePoints >= platinum),
            CustomerTier.Gold => customers.Where(c => c.LifetimePoints >= gold && c.LifetimePoints < platinum),
            CustomerTier.Silver => customers.Where(c => c.LifetimePoints >= silver && c.LifetimePoints < gold),
            _ => customers.Where(c => c.LifetimePoints < silver)
        };
    }

    public static LoyaltySettingsDto ToDto(this LoyaltySettings s) => new()
    {
        IsEnabled = s.IsEnabled,
        AmountPerPoint = s.AmountPerPoint,
        SilverThreshold = s.SilverThreshold,
        GoldThreshold = s.GoldThreshold,
        PlatinumThreshold = s.PlatinumThreshold,
        RedemptionEnabled = s.RedemptionEnabled,
        PointValue = s.PointValue,
        MinRedeemPoints = s.MinRedeemPoints
    };
}
