using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetSupportInfo;

/// <summary>
/// How to reach PMS support. Anonymous: the sign-in page shows it to a suspended shop's users, who
/// can't sign in. Nothing private: the phone, WhatsApp and email the platform publishes.
/// </summary>
[AllowAnonymousRequest]
public record GetSupportInfoQuery : IRequest<SupportInfoDto>;
