using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Common.Subscriptions;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetMySubscription;

/// <summary>
/// The shop's subscription page and its renewal page: where it stands, its plan and prices, PMS
/// support. The platform's payment accounts only for users with <c>settings.manage</c> (paying is the
/// owner's; a cashier is told to ask them). Still runs once the subscription has expired.
/// </summary>
[AnyAuthenticatedUser]
[AllowedWithoutSubscription]
public record GetMySubscriptionQuery : IRequest<MySubscriptionDto>;
