using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;

namespace PMS.Admin.Application.Features.Payments.RejectPayment;

/// <summary>
/// The money didn't arrive (or not as reported): the payment is rejected with <see cref="Reason"/>,
/// which the shop's owner sees as typed. Its reference can be reported again. A pending payment only.
/// </summary>
[PlatformAdminOnly]
public sealed record RejectPaymentCommand(Guid PaymentId, string Reason) : IRequest<PlatformPaymentDto>;
