using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Application.Common.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.RecordPayment;

/// <summary>
/// The admin records money a shop sent another way (on WhatsApp, say): it is confirmed at once and
/// the shop's paid period moves on by <see cref="Cycle"/>. The reference is checked across every shop.
/// </summary>
[PlatformAdminOnly]
public sealed record RecordPaymentCommand(
    Guid TenantId, string Method, string Cycle, decimal Amount, string Reference, string? PayerNumber, string? Note)
    : IRequest<PlatformPaymentDto>, ISubscriptionPaymentFields;
