using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Login;

public record LoginCommand(LoginRequest Request) : IRequest<AuthResultDto>;
