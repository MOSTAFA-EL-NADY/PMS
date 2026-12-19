using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.ForgotPassword;

/// <summary>
/// Emails a "reset your password" link to the account with this email, if there is one. The answer
/// is the same either way, so nobody learns from it which emails have an account.
/// </summary>
[AllowAnonymousRequest]
public record ForgotPasswordCommand(ForgotPasswordRequest Request) : IRequest;
