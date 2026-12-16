using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Pricing;
using PMS.Application.Features.Pricing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.SetPromotionActive;

public class SetPromotionActiveCommandHandler : IRequestHandler<SetPromotionActiveCommand, PromotionDto>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IGenericRepository<SalesOrderDiscount> _discounts;
    private readonly IUnitOfWork _uow;

    public SetPromotionActiveCommandHandler(IGenericRepository<Promotion> promotions, IGenericRepository<SalesOrderDiscount> discounts, IUnitOfWork uow)
    {
        _promotions = promotions; _discounts = discounts; _uow = uow;
    }

    public async Task<PromotionDto> Handle(SetPromotionActiveCommand command, CancellationToken ct)
    {
        var promotion = await _promotions.QueryTracked().FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Promotion.NotFound, "Promotion not found.");
        promotion.IsActive = command.IsActive;
        await _uow.SaveChangesAsync(ct);

        return (await _promotions.Query().Where(p => p.Id == promotion.Id)
            .ToDtosAsync(_discounts.Query(), DateTime.UtcNow, ct)).First();
    }
}
