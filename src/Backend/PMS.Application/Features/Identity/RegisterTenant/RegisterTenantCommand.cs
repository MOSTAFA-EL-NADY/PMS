using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.RegisterTenant;

public record RegisterTenantCommand(RegisterRequest Request) : IRequest<AuthResultDto>;
