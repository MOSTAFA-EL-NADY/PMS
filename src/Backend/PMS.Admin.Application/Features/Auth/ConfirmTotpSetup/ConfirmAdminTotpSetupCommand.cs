using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.ConfirmTotpSetup;

/// <summary>First sign-in only: a code from the app confirms the new secret and completes the sign-in.</summary>
[AdminSignInStep(AdminTokenPurposes.TotpSetup)]
public sealed record ConfirmAdminTotpSetupCommand(string Code) : IRequest<AdminSessionDto>;
