using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;

namespace PMS.Admin.Application.Features.Payments.ConfirmPayment;

/// <summary>
/// The money arrived: the shop's paid period moves on by the payment's cycle (from when it ends, or
/// from now if it has ended) and the shop is active again on its next request. A pending payment only;
/// two confirmations at the same moment extend the period once.
/// </summary>
[PlatformAdminOnly]
public sealed record ConfirmPaymentCommand(Guid PaymentId, string? Note) : IRequest<PlatformPaymentDto>;
