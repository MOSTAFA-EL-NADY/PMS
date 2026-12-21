using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.ProductManagement.RemoveAttribute;

public class RemoveAttributeCommandHandler : IRequestHandler<RemoveAttributeCommand, bool>
{
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IGenericRepository<VariantAttributeMap> _variantValues;
    private readonly IUnitOfWork _uow;

    public RemoveAttributeCommandHandler(
        IGenericRepository<ProductAttribute> attributes, IGenericRepository<VariantAttributeMap> variantValues, IUnitOfWork uow)
    {
        _attributes = attributes;
        _variantValues = variantValues;
        _uow = uow;
    }

    public async Task<bool> Handle(RemoveAttributeCommand request, CancellationToken ct)
    {
        var key = AttributeKey.Normalize(request.Key);
        var attribute = await _attributes.QueryTracked()
            .FirstOrDefaultAsync(a => a.CategoryId == request.CategoryId && a.Key == key, ct);
        if (attribute is null) return false;
        // A saved variant's value of this attribute would be lost (the database refuses it too).
        if (await _variantValues.Query().AnyAsync(m => m.Value!.AttributeId == attribute.Id, ct))
            throw new BusinessRuleException(ErrorCodes.Category.AttributeInUse,
                "Products use this attribute; it can't be removed.", ("key", key));
        _attributes.Remove(attribute);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
