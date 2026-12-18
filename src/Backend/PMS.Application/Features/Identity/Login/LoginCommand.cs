using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Login;

[AllowAnonymousRequest]
public record LoginCommand(LoginRequest Request) : IRequest<AuthResultDto>;
