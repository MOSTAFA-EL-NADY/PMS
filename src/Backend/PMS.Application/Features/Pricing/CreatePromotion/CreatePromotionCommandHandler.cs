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

namespace PMS.Application.Features.Pricing.CreatePromotion;

public class CreatePromotionCommandHandler : IRequestHandler<CreatePromotionCommand, PromotionDto>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<SalesOrderDiscount> _discounts;
    private readonly IUnitOfWork _uow;

    public CreatePromotionCommandHandler(IGenericRepository<Promotion> promotions, IGenericRepository<Category> categories,
        IGenericRepository<Product> products, IGenericRepository<SalesOrderDiscount> discounts, IUnitOfWork uow)
    {
        _promotions = promotions; _categories = categories; _products = products; _discounts = discounts; _uow = uow;
    }

    public async Task<PromotionDto> Handle(CreatePromotionCommand command, CancellationToken ct)
    {
        await PromotionRules.EnsureTargetsExistAsync(command.Request, _categories, _products, ct);

        var promotion = new Promotion();
        promotion.Apply(command.Request);
        await _promotions.AddAsync(promotion, ct);
        await _uow.SaveChangesAsync(ct);

        return (await _promotions.Query().Where(p => p.Id == promotion.Id)
            .ToDtosAsync(_discounts.Query(), DateTime.UtcNow, ct)).First();
    }
}
