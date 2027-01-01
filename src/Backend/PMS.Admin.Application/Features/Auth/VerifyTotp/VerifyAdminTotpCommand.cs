using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;

namespace PMS.Admin.Application.Features.Auth.VerifyTotp;

/// <summary>Second sign-in step: the code from the authenticator app. Each code works once.</summary>
[AdminSignInStep(AdminTokenPurposes.TotpVerify)]
public sealed record VerifyAdminTotpCommand(string Code) : IRequest<AdminSessionDto>;
