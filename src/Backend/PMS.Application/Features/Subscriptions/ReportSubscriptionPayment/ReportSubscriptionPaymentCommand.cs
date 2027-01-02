using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Common.Subscriptions;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Subscriptions.ReportSubscriptionPayment;

/// <summary>
/// The shop's owner says they sent PMS money (InstaPay or Vodafone Cash) for a cycle: it waits
/// (<c>pending</c>) until a platform admin confirms or rejects it. One pending payment per shop; a
/// reference can be reported once across every shop. <see cref="ClientRequestId"/> makes a second
/// press return the first payment. Runs once the subscription has expired (that is when it is needed most).
/// </summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
[AllowedWithoutSubscription]
public sealed record ReportSubscriptionPaymentCommand(
    Guid ClientRequestId, string Method, string Cycle, decimal Amount, string Reference, string? PayerNumber)
    : IRequest<SubscriptionPaymentDto>, ISubscriptionPaymentFields;
