using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.SalesAndPos.GetPosItemsSnapshot;

public class GetPosItemsSnapshotQueryValidator : CursorQueryValidator<GetPosItemsSnapshotQuery>
{
    public GetPosItemsSnapshotQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
    }
}
