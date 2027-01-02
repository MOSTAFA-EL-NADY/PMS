using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;

namespace PMS.Admin.Application.Features.Payments.ConfirmPayment;

public sealed class ConfirmPaymentCommandHandler : IRequestHandler<ConfirmPaymentCommand, PlatformPaymentDto>
{
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly ISubscriptionEmails _emails;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Tenant> _shops;
    private readonly TimeProvider _clock;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ConfirmPaymentCommandHandler> _logger;

    public ConfirmPaymentCommandHandler(IGenericRepository<SubscriptionPayment> payments, IGenericRepository<TenantSubscription> subscriptions,
        IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin, ISubscriptionEmails emails, IGenericRepository<User> users, IGenericRepository<Tenant> shops, TimeProvider clock, IUnitOfWork uow,
        ILogger<ConfirmPaymentCommandHandler> logger)
    {
        _payments = payments; _subscriptions = subscriptions; _audit = audit; _admin = admin; _emails = emails; _users = users; _shops = shops; _clock = clock; _uow = uow; _logger = logger;
    }

    public async Task<PlatformPaymentDto> Handle(ConfirmPaymentCommand request, CancellationToken ct)
    {
        var payment = await _payments.QueryTracked().FindTrackedAsync(request.PaymentId, ct);
        PaymentDecisions.EnsurePending(payment.Status);
        var subscription = await _subscriptions.QueryTracked().FindTrackedAsync(payment.TenantID, ct);

        var before = PaymentPeriods.Confirm(payment, subscription, _admin.AdminId, _clock.GetUtcNow().UtcDateTime);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PaymentConfirmed, _admin, payment.TenantID, payment.Id,
            new AuditNote(null, AuditNote.Clean(request.Note), SubscriptionLookups.Iso(before), SubscriptionLookups.Iso(payment.PeriodTo))), ct);
        await PaymentDecisions.SaveAsync(_uow, _payments, request.PaymentId, ct);

        _logger.LogInformation("Admin {AdminId} confirmed payment {PaymentId} of tenant {TenantId}; period ends {End:O}",
            _admin.AdminId, payment.Id, payment.TenantID, payment.PeriodTo);
        // After the save: an email that fails never undoes the decision.
        await _emails.TellShopAsync(_users.Query(), _shops.Query(), payment, ct);
        return await _payments.Query().RowAsync(payment.Id, ct);
    }
}
