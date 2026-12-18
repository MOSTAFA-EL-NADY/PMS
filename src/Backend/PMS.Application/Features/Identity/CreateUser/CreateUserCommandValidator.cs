using FluentValidation;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.Identity.CreateUser;

public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Request.Username).ValidUsername();
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress().MaximumLength(FieldLengths.Email);
        RuleFor(x => x.Request.Password).ValidPassword();
        RuleFor(x => x.Request.Role).ValidRole();
        RuleFor(x => x.Request.StoreId).StoreForRole(x => x.Request.Role);
        RuleFor(x => x.Request.PreferredLanguage).ValidLanguage();
    }
}
