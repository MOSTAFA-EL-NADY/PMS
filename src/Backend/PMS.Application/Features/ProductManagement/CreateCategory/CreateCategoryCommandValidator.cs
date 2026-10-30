using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.CreateCategory;

public class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldLengths.CategoryName);
}
