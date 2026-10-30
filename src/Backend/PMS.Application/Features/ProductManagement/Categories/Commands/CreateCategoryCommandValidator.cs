using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.Commands;

public class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldLengths.CategoryName);
}
