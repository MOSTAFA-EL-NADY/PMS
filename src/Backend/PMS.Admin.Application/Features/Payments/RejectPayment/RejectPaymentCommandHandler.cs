using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.RejectPayment;

public sealed class RejectPaymentCommandHandler : IRequestHandler<RejectPaymentCommand, PlatformPaymentDto>
{
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly ISubscriptionEmails _emails;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Tenant> _shops;
    private readonly TimeProvider _clock;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RejectPaymentCommandHandler> _logger;

    public RejectPaymentCommandHandler(IGenericRepository<SubscriptionPayment> payments, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin admin, ISubscriptionEmails emails, IGenericRepository<User> users, IGenericRepository<Tenant> shops, TimeProvider clock, IUnitOfWork uow, ILogger<RejectPaymentCommandHandler> logger)
    {
        _payments = payments; _audit = audit; _admin = admin; _emails = emails; _users = users; _shops = shops; _clock = clock; _uow = uow; _logger = logger;
    }

    public async Task<PlatformPaymentDto> Handle(RejectPaymentCommand request, CancellationToken ct)
    {
        var payment = await _payments.QueryTracked().FindTrackedAsync(request.PaymentId, ct);
        PaymentDecisions.EnsurePending(payment.Status);

        var reason = request.Reason.Trim();
        payment.Status = SubscriptionPaymentStatuses.Rejected;
        payment.RejectReason = reason;
        payment.DecidedAt = _clock.GetUtcNow().UtcDateTime;
        payment.DecidedByAdminId = _admin.AdminId;

        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PaymentRejected, _admin, payment.TenantID, payment.Id,
            new AuditNote(null, reason)), ct);
        await PaymentDecisions.SaveAsync(_uow, _payments, request.PaymentId, ct);

        _logger.LogInformation("Admin {AdminId} rejected payment {PaymentId} of tenant {TenantId}", _admin.AdminId, payment.Id, payment.TenantID);
        // After the save: an email that fails never undoes the decision.
        await _emails.TellShopAsync(_users.Query(), _shops.Query(), payment, ct);
        return await _payments.Query().RowAsync(payment.Id, ct);
    }
}
