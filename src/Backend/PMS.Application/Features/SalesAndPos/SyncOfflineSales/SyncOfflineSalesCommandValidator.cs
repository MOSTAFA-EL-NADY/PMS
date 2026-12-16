using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.Application.Common.Pricing;
using FluentValidation;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SyncOfflineSales;

/// <summary>
/// Shape of the batch and of every sale in it. A malformed sale is a device bug, so it fails the
/// whole request; rules that need the database (unknown store, item, cashier) reject one sale only.
/// </summary>
public class SyncOfflineSalesCommandValidator : AbstractValidator<SyncOfflineSalesCommand>
{
    public SyncOfflineSalesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();

        RuleFor(x => x.Request.Sales).NotEmpty();
        RuleFor(x => x.Request.Sales)
            .Must(sales => sales.Count <= SaleLimits.MaxSyncBatchSize)
            .WithMessage($"At most {SaleLimits.MaxSyncBatchSize} offline sales per sync.")
            .WithErrorCode(ErrorCodes.Sale.SyncBatchTooLarge)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = SaleLimits.MaxSyncBatchSize });
        RuleFor(x => x.Request.Sales)
            .Must(sales => sales.Select(s => s.Id).Distinct().Count() == sales.Count)
            .WithMessage("The same sale id appears twice in this sync.")
            .WithErrorCode(ErrorCodes.Sale.SyncDuplicateId);

        RuleForEach(x => x.Request.Sales).SetValidator(new OfflineSaleValidator());
    }
}

public class OfflineSaleValidator : AbstractValidator<OfflineSaleRequest>
{
    public OfflineSaleValidator()
    {
        RuleFor(s => s.Id).NotEmpty();
        RuleFor(s => s.StoreId).NotEmpty();
        RuleFor(s => s.TransactionDateTime).NotEmpty()
            .LessThanOrEqualTo(_ => DateTime.UtcNow.AddMinutes(SaleLimits.SyncClockSkewMinutes));

        RuleFor(s => s.Lines).NotEmpty()
            .WithMessage("The sale has no lines.")
            .WithErrorCode(ErrorCodes.Sale.EmptyCart);
        RuleForEach(s => s.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.VariantId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).LessThanOrEqualTo(SaleLimits.MaxLineQuantity);
            line.RuleFor(l => l.UnitPrice).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.TaxRatePercent).InclusiveBetween(0m, SaleLimits.MaxTaxRatePercent);
            line.RuleForEach(l => l.Discounts).ChildRules(d =>
            {
                d.RuleFor(x => x.Source)
                    .Must(code => PricingCodes.TryParse(code, out DiscountSource s) && s != DiscountSource.ManualOrder)
                    .WithMessage(x => $"Unknown line discount source '{x.Source}'.")
                    .WithErrorCode(ErrorCodes.Discount.InvalidKind)
                    .WithState(x => new Dictionary<string, object?> { ["kind"] = x.Source });
                d.RuleFor(x => x.Kind)
                    .Must(code => code is null || PricingCodes.TryParse(code, out DiscountKind _))
                    .WithMessage(x => $"Unknown discount kind '{x.Kind}'.")
                    .WithErrorCode(ErrorCodes.Discount.InvalidKind)
                    .WithState(x => new Dictionary<string, object?> { ["kind"] = x.Kind });
                d.RuleFor(x => x.Amount).GreaterThanOrEqualTo(0m);
                d.RuleFor(x => x.Name).MaximumLength(FieldLengths.PromotionName);
                d.RuleFor(x => x.Reason).MaximumLength(FieldLengths.DiscountReason);
            });
        });
        RuleFor(s => s.OrderDiscount!).SetValidator(new ManualDiscountRequestValidator()).When(s => s.OrderDiscount is not null);

        RuleFor(s => s.Payments).NotEmpty()
            .WithMessage("At least one payment is required.")
            .WithErrorCode(ErrorCodes.Payment.Required);
        RuleForEach(s => s.Payments).SetValidator(new PaymentRequestValidator());
        RuleForEach(s => s.Payments)
            .Must(p => !PaymentRequestValidator.IsPoints(p))
            .WithMessage("Points can't be spent offline.")
            .WithErrorCode(ErrorCodes.Payment.PointsOffline);
    }
}
