using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.MarkSaleReviewed;

public class MarkSaleReviewedCommandHandler : IRequestHandler<MarkSaleReviewedCommand, SalesOrderDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly SaleLoyalty _loyalty;
    private readonly IUnitOfWork _uow;

    public MarkSaleReviewedCommandHandler(IGenericRepository<SalesOrder> orders, SaleLoyalty loyalty, IUnitOfWork uow)
    {
        _orders = orders; _loyalty = loyalty; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(MarkSaleReviewedCommand command, CancellationToken ct)
    {
        var order = await _orders.QueryTracked().FirstOrDefaultAsync(o => o.Id == command.OrderId, ct)
            ?? throw new NotFoundException(ErrorCodes.Sale.NotFound, "Sale not found.");
        order.MarkReviewed(command.UserId, DateTime.UtcNow);
        await _uow.SaveChangesAsync(ct);
        return (await _orders.Query().FindDtoAsync(order.Id, await _loyalty.IsEnabledAsync(ct), ct))!;
    }
}
