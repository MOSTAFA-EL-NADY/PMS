using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.ResetPassword;

/// <summary>Sets a new password with the token from a "forgot password" email. The user then signs in.</summary>
[AllowAnonymousRequest]
public record ResetPasswordCommand(ResetPasswordWithTokenRequest Request) : IRequest;
