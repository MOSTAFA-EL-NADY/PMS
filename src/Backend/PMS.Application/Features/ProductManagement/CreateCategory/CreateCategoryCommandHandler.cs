using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.CreateCategory;

public class CreateCategoryCommandHandler : IRequestHandler<CreateCategoryCommand, Guid>
{
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IUnitOfWork _uow;

    public CreateCategoryCommandHandler(
        IGenericRepository<Category> categories,
        IGenericRepository<ProductAttribute> attributes,
        IUnitOfWork uow)
    {
        _categories = categories;
        _attributes = attributes;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateCategoryCommand request, CancellationToken ct)
    {
        try
        {
            return await SaveAsync(request, ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // Another save made the same category (or attribute) at the same moment (B13). Run once
            // more: it now finds that category and reuses it, as an existing name always is.
            _uow.DiscardChanges();
            return await SaveAsync(request, ct);
        }
    }

    private async Task<Guid> SaveAsync(CreateCategoryCommand request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var wanted = (request.Attributes ?? [])
            .Select(a => (Key: CreateCategoryCommandValidator.KeyOf(a), Label: a.Label.Trim()))
            .ToList();

        // An existing name (any case) is reused: only the attributes it lacks are added, like AddAttribute.
        var existing = await _categories.Query().FirstOrDefaultAsync(c => c.Name.ToLower() == name.ToLower(), ct);
        if (existing is not null)
        {
            var keys = wanted.Select(w => w.Key).ToList();
            var have = await _attributes.Query()
                .Where(a => a.CategoryId == existing.Id && keys.Contains(a.Key))
                .Select(a => a.Key)
                .ToListAsync(ct);
            var missing = wanted.Where(w => !have.Contains(w.Key)).ToList();
            if (missing.Count == 0) return existing.Id;

            foreach (var (key, label) in missing)
                await _attributes.AddAsync(new ProductAttribute { CategoryId = existing.Id, Key = key, Label = label }, ct);
            await _uow.SaveChangesAsync(ct);
            return existing.Id;
        }

        // The category and its attributes go in with one save, so one transaction.
        var category = new Category { Name = name };
        foreach (var (key, label) in wanted)
            category.Attributes.Add(new ProductAttribute { Key = key, Label = label });
        await _categories.AddAsync(category, ct);
        await _uow.SaveChangesAsync(ct);
        return category.Id;
    }
}
