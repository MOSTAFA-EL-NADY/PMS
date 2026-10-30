using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.DeleteCategory;

public class DeleteCategoryCommandHandler : IRequestHandler<DeleteCategoryCommand, bool>
{
    private readonly IGenericRepository<Category> _categories;
    private readonly IUnitOfWork _uow;

    public DeleteCategoryCommandHandler(IGenericRepository<Category> categories, IUnitOfWork uow)
    {
        _categories = categories;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteCategoryCommand request, CancellationToken ct)
    {
        var category = await _categories.QueryTracked().FirstOrDefaultAsync(c => c.Id == request.Id, ct);
        if (category is null) return false;
        _categories.Remove(category);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
