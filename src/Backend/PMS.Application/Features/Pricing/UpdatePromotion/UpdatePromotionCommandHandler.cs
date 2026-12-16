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

namespace PMS.Application.Features.Pricing.UpdatePromotion;

public class UpdatePromotionCommandHandler : IRequestHandler<UpdatePromotionCommand, PromotionDto>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IGenericRepository<PromotionTarget> _targets;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<SalesOrderDiscount> _discounts;
    private readonly IUnitOfWork _uow;

    public UpdatePromotionCommandHandler(IGenericRepository<Promotion> promotions, IGenericRepository<PromotionTarget> targets,
        IGenericRepository<Category> categories, IGenericRepository<Product> products,
        IGenericRepository<SalesOrderDiscount> discounts, IUnitOfWork uow)
    {
        _promotions = promotions; _targets = targets; _categories = categories; _products = products;
        _discounts = discounts; _uow = uow;
    }

    public async Task<PromotionDto> Handle(UpdatePromotionCommand command, CancellationToken ct)
    {
        var promotion = await _promotions.QueryTracked().Include(p => p.Targets)
            .FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Promotion.NotFound, "Promotion not found.");
        await PromotionRules.EnsureTargetsExistAsync(command.Request, _categories, _products, ct);

        foreach (var old in promotion.Targets.ToList()) _targets.Remove(old);
        promotion.Apply(command.Request);
        // Ids are made client-side, so EF would take targets found through the navigation for existing rows.
        foreach (var target in promotion.Targets) await _targets.AddAsync(target, ct);
        await _uow.SaveChangesAsync(ct);

        return (await _promotions.Query().Where(p => p.Id == promotion.Id)
            .ToDtosAsync(_discounts.Query(), DateTime.UtcNow, ct)).First();
    }
}
