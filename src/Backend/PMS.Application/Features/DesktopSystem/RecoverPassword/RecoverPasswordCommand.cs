using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.RecoverPassword;

/// <summary>
/// Desktop edition, sign-in page: the owner forgot their password and there's no email to send a
/// link to. The recovery key from setup proves it is them; the new password ends every session.
/// Staff ask the owner for a temporary password instead (Users screen).
/// </summary>
[AllowAnonymousRequest]
[AllowedWithoutLicense]
public record RecoverPasswordCommand(RecoverPasswordRequest Request) : IRequest;
