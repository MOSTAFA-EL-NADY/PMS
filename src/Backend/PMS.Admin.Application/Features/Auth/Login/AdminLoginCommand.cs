using MediatR;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Application.Common.Security;

namespace PMS.Admin.Application.Features.Auth.Login;

/// <summary>First sign-in step: email and password. The answer opens only the two-factor step.</summary>
[AllowAnonymousRequest]
public sealed record AdminLoginCommand(string Email, string Password) : IRequest<AdminSignInStepDto>;
