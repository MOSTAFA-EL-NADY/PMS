using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Commands;

public record LoginCommand(LoginRequest Request) : IRequest<AuthResultDto>;
