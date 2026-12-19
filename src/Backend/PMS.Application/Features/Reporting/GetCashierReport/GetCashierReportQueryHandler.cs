using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCashierReport;

public class GetCashierReportQueryHandler : IRequestHandler<GetCashierReportQuery, PagedResult<CashierReportRowDto>>
{
    private readonly CashierRepositories _repos;
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentUserPermissions _permissions;
    private readonly IPaginator _paginator;

    public GetCashierReportQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesOrderDiscount> discounts,
        IGenericRepository<Payment> payments, IGenericRepository<SalesReturn> returns,
        IGenericRepository<SalesReturnLine> returnLines, IGenericRepository<User> users,
        ICurrentUserPermissions permissions, IPaginator paginator)
    {
        _repos = new CashierRepositories(orders, discounts, payments, returns, returnLines);
        _users = users; _permissions = permissions; _paginator = paginator;
    }

    public async Task<PagedResult<CashierReportRowDto>> Handle(GetCashierReportQuery request, CancellationToken ct)
    {
        var access = await _permissions.GetAccessAsync(ct);
        Guid? onlyUser = access.Has(Permissions.Sales.ViewAll) ? null : access.UserId;

        var rows = _repos.Query(ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId, onlyUser)
            .SumPerUser()
            .OrderByDescending(s => s.Gross - s.RefundNet).ThenBy(s => s.UserId);

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var ids = items.Select(x => x.UserId).ToList();
            var names = await _users.Query().AsNoTracking().Where(u => ids.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Username, token);
            return items.Select(x => x.Fill(new CashierReportRowDto
            {
                UserId = x.UserId,
                Cashier = names.GetValueOrDefault(x.UserId, string.Empty)
            })).ToList();
        }, ct);
    }
}
