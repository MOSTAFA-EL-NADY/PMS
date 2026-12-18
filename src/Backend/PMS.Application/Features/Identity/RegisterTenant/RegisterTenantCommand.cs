using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.RegisterTenant;

[AllowAnonymousRequest]
public record RegisterTenantCommand(RegisterRequest Request) : IRequest<AuthResultDto>;
