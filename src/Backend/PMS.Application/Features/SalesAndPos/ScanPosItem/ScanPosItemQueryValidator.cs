using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.SalesAndPos.ScanPosItem;

public class ScanPosItemQueryValidator : AbstractValidator<ScanPosItemQuery>
{
    public ScanPosItemQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(Math.Max(FieldLengths.Sku, FieldLengths.Barcode));
    }
}
