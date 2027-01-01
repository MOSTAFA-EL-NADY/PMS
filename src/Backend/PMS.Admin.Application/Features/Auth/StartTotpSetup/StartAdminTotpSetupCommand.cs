using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.StartTotpSetup;

/// <summary>First sign-in only: a new secret for the authenticator app, kept until a code confirms it.</summary>
[AdminSignInStep(AdminTokenPurposes.TotpSetup)]
public sealed record StartAdminTotpSetupCommand : IRequest<AdminTotpSetupDto>;
