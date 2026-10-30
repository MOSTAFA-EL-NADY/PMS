using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.RemoveAttribute;

public class RemoveAttributeCommandHandler : IRequestHandler<RemoveAttributeCommand, bool>
{
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IUnitOfWork _uow;

    public RemoveAttributeCommandHandler(IGenericRepository<ProductAttribute> attributes, IUnitOfWork uow)
    {
        _attributes = attributes;
        _uow = uow;
    }

    public async Task<bool> Handle(RemoveAttributeCommand request, CancellationToken ct)
    {
        var key = AttributeKey.Normalize(request.Key);
        var attribute = await _attributes.QueryTracked()
            .FirstOrDefaultAsync(a => a.CategoryId == request.CategoryId && a.Key == key, ct);
        if (attribute is null) return false;
        _attributes.Remove(attribute);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
