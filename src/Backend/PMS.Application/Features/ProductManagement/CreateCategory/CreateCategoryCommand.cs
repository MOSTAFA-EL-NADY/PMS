using MediatR;

namespace PMS.Application.Features.ProductManagement.CreateCategory;

/// <summary>An attribute to create with the category. The key defaults to the label, normalized.</summary>
public record NewCategoryAttribute(string Label, string? Key = null);

/// <summary>
/// Creates a category, with its attributes, in one save. If a category with that name already
/// exists (ignoring case) its id is returned and any attribute it lacks is added.
/// </summary>
public record CreateCategoryCommand(string Name, IReadOnlyList<NewCategoryAttribute>? Attributes = null) : IRequest<Guid>;
