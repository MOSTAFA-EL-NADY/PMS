using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pricing;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.Common;

/// <summary>Rules shared by creating and editing a promotion.</summary>
internal static class PromotionRules
{
    public static void Validate<T>(this AbstractValidator<T> v, Func<T, SavePromotionRequest> request)
    {
        v.RuleFor(x => request(x).Name).NotEmpty().MaximumLength(FieldLengths.PromotionName);

        v.RuleFor(x => request(x).Type)
            .Must(t => PricingCodes.TryParse(t, out PromotionType _))
            .WithMessage(x => $"Unknown promotion type '{request(x).Type}'.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidType)
            .WithState(x => new Dictionary<string, object?> { ["type"] = request(x).Type });
        v.RuleFor(x => request(x).Scope)
            .Must(s => PricingCodes.TryParse(s, out PromotionScope _))
            .WithMessage(x => $"Unknown promotion scope '{request(x).Scope}'.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidScope)
            .WithState(x => new Dictionary<string, object?> { ["scope"] = request(x).Scope });

        // Percentage: (0, 100) - only buy X get Y makes an item free; fixed: > 0; buy X get Y: both quantities 1..max.
        v.RuleFor(x => request(x).Value)
            .Must((x, value) => !Is(request(x), PromotionType.Percentage) || (value > 0 && value < PromotionLimits.MaxPercent))
            .WithMessage("A percentage is more than 0 and less than 100.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidValue)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = PromotionLimits.MaxPercent });
        v.RuleFor(x => request(x).Value)
            .Must((x, value) => !Is(request(x), PromotionType.Fixed) || value > 0)
            .WithMessage("A fixed discount is more than 0.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidValue)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = PromotionLimits.MaxPercent });
        v.RuleFor(x => request(x))
            .Must(r => !Is(r, PromotionType.BuyXGetY) || (InRange(r.BuyQuantity) && InRange(r.GetQuantity)))
            .WithName("buyQuantity")
            .WithMessage("Buy and get quantities are between 1 and 100.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidBuyGet)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = PromotionLimits.MaxBuyGetQuantity });

        v.RuleFor(x => request(x).EndsAt)
            .Must((x, end) => end is null || end > request(x).StartsAt)
            .WithMessage("A promotion ends after it starts.")
            .WithErrorCode(ErrorCodes.Promotion.InvalidPeriod);
        v.RuleFor(x => request(x).StartsAt).NotEmpty();

        v.RuleFor(x => request(x))
            .Must(r => !IsScope(r, PromotionScope.Categories) || r.CategoryIds.Count > 0)
            .WithName("categoryIds")
            .WithMessage("Choose at least one category.")
            .WithErrorCode(ErrorCodes.Promotion.TargetRequired);
        v.RuleFor(x => request(x))
            .Must(r => !IsScope(r, PromotionScope.Products) || r.ProductIds.Count > 0)
            .WithName("productIds")
            .WithMessage("Choose at least one product.")
            .WithErrorCode(ErrorCodes.Promotion.TargetRequired);
        v.RuleFor(x => request(x).CategoryIds.Count).LessThanOrEqualTo(PromotionLimits.MaxTargets).OverridePropertyName("categoryIds");
        v.RuleFor(x => request(x).ProductIds.Count).LessThanOrEqualTo(PromotionLimits.MaxTargets).OverridePropertyName("productIds");
    }

    /// <summary>Every listed category/product belongs to the tenant (<c>CATEGORY.NOT_FOUND</c> / <c>PRODUCT.NOT_FOUND</c>).</summary>
    public static async Task EnsureTargetsExistAsync(
        SavePromotionRequest r, IGenericRepository<Category> categories, IGenericRepository<Product> products, CancellationToken ct)
    {
        PricingCodes.TryParse(r.Scope, out PromotionScope scope);
        if (scope == PromotionScope.Categories)
        {
            var ids = r.CategoryIds.Distinct().ToList();
            if (await categories.Query().CountAsync(c => ids.Contains(c.Id), ct) != ids.Count)
                throw new NotFoundException(ErrorCodes.Category.NotFound, "A chosen category does not exist.");
        }
        if (scope == PromotionScope.Products)
        {
            var ids = r.ProductIds.Distinct().ToList();
            if (await products.Query().CountAsync(p => ids.Contains(p.Id), ct) != ids.Count)
                throw new NotFoundException(ErrorCodes.Product.NotFound, "A chosen product does not exist.");
        }
    }

    /// <summary>Copies a validated request onto the promotion, replacing its targets.</summary>
    public static void Apply(this Promotion promotion, SavePromotionRequest r)
    {
        PricingCodes.TryParse(r.Type, out PromotionType type);
        PricingCodes.TryParse(r.Scope, out PromotionScope scope);
        promotion.Name = r.Name.Trim();
        promotion.Type = type;
        promotion.Value = type == PromotionType.BuyXGetY ? 0 : Math.Round(r.Value, DecimalPrecision.PriceScale, MidpointRounding.AwayFromZero);
        promotion.BuyQuantity = type == PromotionType.BuyXGetY ? r.BuyQuantity : 0;
        promotion.GetQuantity = type == PromotionType.BuyXGetY ? r.GetQuantity : 0;
        promotion.Scope = scope;
        promotion.StartsAt = AsUtc(r.StartsAt);
        promotion.EndsAt = r.EndsAt is { } end ? AsUtc(end) : null;
        promotion.IsActive = r.IsActive;

        promotion.Targets.Clear();
        var targets = scope switch
        {
            PromotionScope.Categories => r.CategoryIds.Distinct().Select(id => new PromotionTarget { CategoryId = id }),
            PromotionScope.Products => r.ProductIds.Distinct().Select(id => new PromotionTarget { ProductId = id }),
            _ => []
        };
        foreach (var target in targets) promotion.Targets.Add(target);
    }

    private static bool Is(SavePromotionRequest r, PromotionType type)
        => PricingCodes.TryParse(r.Type, out PromotionType t) && t == type;

    private static bool IsScope(SavePromotionRequest r, PromotionScope scope)
        => PricingCodes.TryParse(r.Scope, out PromotionScope s) && s == scope;

    private static bool InRange(int quantity) => quantity >= 1 && quantity <= PromotionLimits.MaxBuyGetQuantity;

    private static DateTime AsUtc(DateTime value)
        => value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
}
