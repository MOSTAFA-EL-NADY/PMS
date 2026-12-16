using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetLoyaltyLedger;

public class GetLoyaltyLedgerQueryHandler : IRequestHandler<GetLoyaltyLedgerQuery, PagedResult<LoyaltyTransactionDto>>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<LoyaltyTransaction> _entries;
    private readonly IPaginator _paginator;

    public GetLoyaltyLedgerQueryHandler(
        IGenericRepository<Customer> customers, IGenericRepository<LoyaltyTransaction> entries, IPaginator paginator)
    {
        _customers = customers; _entries = entries; _paginator = paginator;
    }

    public async Task<PagedResult<LoyaltyTransactionDto>> Handle(GetLoyaltyLedgerQuery request, CancellationToken ct)
    {
        if (!await _customers.Query().AnyAsync(c => c.Id == request.CustomerId, ct))
            throw new NotFoundException(ErrorCodes.Customer.NotFound, "Customer not found.");

        var rows = _entries.Query()
            .Where(t => t.CustomerId == request.CustomerId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new
            {
                t.Id,
                t.Type,
                t.Points,
                t.CreatedAt,
                User = t.User!.Username,
                t.SalesOrderId,
                OrderNumber = t.SalesOrder != null ? (long?)t.SalesOrder.ReceiptNumber : null,
                t.SalesReturnId,
                ReturnNumber = t.SalesReturn != null ? (long?)t.SalesReturn.ReturnNumber : null,
                t.Note
            });

        return await _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(t => new LoyaltyTransactionDto
            {
                Id = t.Id,
                Type = LoyaltyCodes.ToCode(t.Type),
                Points = t.Points,
                CreatedAt = t.CreatedAt,
                User = t.User,
                OrderId = t.SalesOrderId,
                OrderNumber = t.OrderNumber?.ToString(CultureInfo.InvariantCulture),
                ReturnId = t.SalesReturnId,
                ReturnNumber = t.ReturnNumber?.ToString(CultureInfo.InvariantCulture),
                Note = t.Note
            }).ToList(), ct);
    }
}
