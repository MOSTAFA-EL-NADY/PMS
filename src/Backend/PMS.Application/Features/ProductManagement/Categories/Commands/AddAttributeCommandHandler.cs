using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.ProductManagement.Commands;

public class AddAttributeCommandHandler : IRequestHandler<AddAttributeCommand, bool>
{
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IUnitOfWork _uow;

    public AddAttributeCommandHandler(
        IGenericRepository<Category> categories,
        IGenericRepository<ProductAttribute> attributes,
        IUnitOfWork uow)
    {
        _categories = categories;
        _attributes = attributes;
        _uow = uow;
    }

    public async Task<bool> Handle(AddAttributeCommand request, CancellationToken ct)
    {
        var category = await _categories.Query().FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException(ErrorCodes.Category.NotFound, "Category not found.");

        var key = AttributeKey.Normalize(request.Key);
        if (string.IsNullOrEmpty(key)) throw new BusinessRuleException(ErrorCodes.Category.AttributeKeyRequired, "Attribute key is required.");

        var exists = await _attributes.Query().AnyAsync(a => a.CategoryId == category.Id && a.Key == key, ct);
        if (exists) return true;

        await _attributes.AddAsync(new ProductAttribute
        {
            CategoryId = category.Id,
            Key = key,
            Label = request.Label.Trim()
        }, ct);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
