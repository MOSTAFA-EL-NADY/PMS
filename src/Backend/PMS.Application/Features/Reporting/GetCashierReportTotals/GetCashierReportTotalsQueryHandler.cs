using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCashierReportTotals;

public class GetCashierReportTotalsQueryHandler : IRequestHandler<GetCashierReportTotalsQuery, CashierReportTotalsDto>
{
    private readonly CashierRepositories _repos;
    private readonly ICurrentUserPermissions _permissions;

    public GetCashierReportTotalsQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesOrderDiscount> discounts,
        IGenericRepository<Payment> payments, IGenericRepository<SalesReturn> returns,
        IGenericRepository<SalesReturnLine> returnLines, ICurrentUserPermissions permissions)
    {
        _repos = new CashierRepositories(orders, discounts, payments, returns, returnLines);
        _permissions = permissions;
    }

    public async Task<CashierReportTotalsDto> Handle(GetCashierReportTotalsQuery request, CancellationToken ct)
    {
        var access = await _permissions.GetAccessAsync(ct);
        Guid? onlyUser = access.Has(Permissions.Sales.ViewAll) ? null : access.UserId;

        var sums = await _repos.Query(ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId, onlyUser)
            .SumAll()
            .FirstOrDefaultAsync(ct);
        return sums is null
            ? new CashierReportTotalsDto()
            : sums.Fill(new CashierReportTotalsDto { CashierCount = sums.Users });
    }
}
