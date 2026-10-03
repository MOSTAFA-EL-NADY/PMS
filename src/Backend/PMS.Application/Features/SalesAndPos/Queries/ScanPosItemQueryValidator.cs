using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.Queries;

public class ScanPosItemQueryValidator : AbstractValidator<ScanPosItemQuery>
{
    public ScanPosItemQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
    }
}
