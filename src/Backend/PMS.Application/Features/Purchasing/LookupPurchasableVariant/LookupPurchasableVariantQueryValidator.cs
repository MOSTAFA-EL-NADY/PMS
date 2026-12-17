using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.LookupPurchasableVariant;

public class LookupPurchasableVariantQueryValidator : AbstractValidator<LookupPurchasableVariantQuery>
{
    public LookupPurchasableVariantQueryValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(Math.Max(FieldLengths.Sku, FieldLengths.Barcode));
    }
}
