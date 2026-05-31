using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Commands;

public record RegisterTenantCommand(RegisterRequest Request) : IRequest<AuthResultDto>;
