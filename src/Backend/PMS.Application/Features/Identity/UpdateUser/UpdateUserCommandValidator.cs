using FluentValidation;
using PMS.Application.Features.Identity.Common;

namespace PMS.Application.Features.Identity.UpdateUser;

public class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.Request.Username).ValidUsername();
        RuleFor(x => x.Request.Role).ValidRole();
        RuleFor(x => x.Request.StoreId).StoreForRole(x => x.Request.Role);
        RuleFor(x => x.Request.PreferredLanguage).NotEmpty().ValidLanguage();
    }
}
