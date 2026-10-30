using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.SetPrimaryProductMedia;

public class SetPrimaryProductMediaCommandHandler : IRequestHandler<SetPrimaryProductMediaCommand, bool>
{
    private readonly IGenericRepository<ProductMedia> _media;
    private readonly IUnitOfWork _uow;

    public SetPrimaryProductMediaCommandHandler(IGenericRepository<ProductMedia> media, IUnitOfWork uow)
    {
        _media = media;
        _uow = uow;
    }

    public async Task<bool> Handle(SetPrimaryProductMediaCommand request, CancellationToken ct)
    {
        var target = await _media.QueryTracked().FirstOrDefaultAsync(m => m.Id == request.MediaId, ct);
        if (target is null) return false;

        var siblings = await _media.QueryTracked()
            .Where(m => m.ProductId == target.ProductId && m.Id != target.Id)
            .ToListAsync(ct);

        foreach (var sibling in siblings) sibling.IsPrimary = false;
        target.IsPrimary = true;

        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
