using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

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
        // Products and subcategories point at it (the database refuses the delete too).
        var id = category.Id;
        if (await _categories.Query().AnyAsync(c => c.Id == id && c.Products.Any(), ct)
            || await _categories.Query().AnyAsync(c => c.ParentCategoryId == id, ct))
            throw new BusinessRuleException(ErrorCodes.Category.InUse, "The category still holds products or subcategories.");
        _categories.Remove(category);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
