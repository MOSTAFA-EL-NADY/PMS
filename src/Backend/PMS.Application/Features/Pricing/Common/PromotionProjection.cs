using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Pricing;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.Common;

internal static class PromotionProjection
{
    /// <summary>Promotions in a given status at <paramref name="now"/> (<see cref="PromotionStatusCodes"/>).</summary>
    public static IQueryable<Promotion> InStatus(this IQueryable<Promotion> promotions, string status, DateTime now) => status switch
    {
        PromotionStatusCodes.Inactive => promotions.Where(p => !p.IsActive),
        PromotionStatusCodes.Scheduled => promotions.Where(p => p.IsActive && p.StartsAt > now),
        PromotionStatusCodes.Expired => promotions.Where(p => p.IsActive && p.StartsAt <= now && p.EndsAt != null && p.EndsAt <= now),
        PromotionStatusCodes.Active => promotions.Where(p => p.IsActive && p.StartsAt <= now && (p.EndsAt == null || p.EndsAt > now)),
        _ => promotions
    };

    /// <summary>Loads the page of promotions as DTOs (two queries: the rows, then their targets and usage).</summary>
    public static async Task<List<PromotionDto>> ToDtosAsync(
        this IQueryable<Promotion> promotions, IQueryable<SalesOrderDiscount> discounts, DateTime now, CancellationToken ct)
    {
        var rows = await promotions
            .Select(p => new
            {
                p.Id, p.Name, p.Type, p.Value, p.BuyQuantity, p.GetQuantity, p.Scope, p.StartsAt, p.EndsAt, p.IsActive,
                Categories = p.Targets.Where(t => t.CategoryId != null)
                    .Select(t => new PromotionTargetDto { Id = t.CategoryId!.Value, Name = t.Category!.Name }).ToList(),
                Products = p.Targets.Where(t => t.ProductId != null)
                    .Select(t => new PromotionTargetDto { Id = t.ProductId!.Value, Name = t.Product!.Name }).ToList(),
                TimesUsed = discounts
                    .Where(d => d.PromotionId == p.Id && d.Order!.Status != OrderStatus.Voided)
                    .Select(d => d.OrderId).Distinct().Count()
            })
            .ToListAsync(ct);

        return rows.Select(p => new PromotionDto
        {
            Id = p.Id,
            Name = p.Name,
            Type = PricingCodes.ToCode(p.Type),
            Value = p.Value,
            BuyQuantity = p.BuyQuantity,
            GetQuantity = p.GetQuantity,
            Scope = PricingCodes.ToCode(p.Scope),
            Categories = p.Categories.OrderBy(c => c.Name).ToList(),
            Products = p.Products.OrderBy(c => c.Name).ToList(),
            StartsAt = p.StartsAt,
            EndsAt = p.EndsAt,
            IsActive = p.IsActive,
            Status = PromotionStatusCodes.For(p.IsActive, p.StartsAt, p.EndsAt, now),
            TimesUsed = p.TimesUsed
        }).ToList();
    }
}
