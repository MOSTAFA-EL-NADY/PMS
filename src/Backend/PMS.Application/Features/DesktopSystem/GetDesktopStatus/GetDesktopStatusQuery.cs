using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetDesktopStatus;

/// <summary>
/// Before sign-in the app asks which edition it talks to and whether this PC still needs its
/// first-run setup. Answers no data of the shop: edition, version, setup flag and license state.
/// </summary>
[AllowAnonymousRequest]
public record GetDesktopStatusQuery : IRequest<DesktopStatusDto>;
