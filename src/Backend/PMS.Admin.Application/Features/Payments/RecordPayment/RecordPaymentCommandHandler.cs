using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Admin.Application.Features.Subscriptions.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.Domain.Subscriptions;

namespace PMS.Admin.Application.Features.Payments.RecordPayment;

public sealed class RecordPaymentCommandHandler : IRequestHandler<RecordPaymentCommand, PlatformPaymentDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly ISubscriptionEmails _emails;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Tenant> _shops;
    private readonly TimeProvider _clock;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RecordPaymentCommandHandler> _logger;

    public RecordPaymentCommandHandler(IGenericRepository<Tenant> tenants, IGenericRepository<SubscriptionPayment> payments,
        IGenericRepository<TenantSubscription> subscriptions, IGenericRepository<PlatformAuditEntry> audit, ICurrentAdmin admin, ISubscriptionEmails emails, IGenericRepository<User> users, IGenericRepository<Tenant> shops,
        TimeProvider clock, IUnitOfWork uow, ILogger<RecordPaymentCommandHandler> logger)
    {
        _tenants = tenants; _payments = payments; _subscriptions = subscriptions; _audit = audit; _admin = admin; _emails = emails; _users = users; _shops = shops;
        _clock = clock; _uow = uow; _logger = logger;
    }

    public async Task<PlatformPaymentDto> Handle(RecordPaymentCommand request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var subscription = await _subscriptions.QueryTracked().FindTrackedAsync(request.TenantId, ct);
        var reference = SubscriptionPaymentRules.NormalizeReference(request.Reference);
        if (await _payments.Query().ReferenceTakenAsync(request.Method, reference, ct)) throw PaymentRows.ReferenceUsed(reference);

        var currency = await _subscriptions.Query().Where(s => s.Id == subscription.Id)
            .Select(s => s.Plan!.CurrencyCode).FirstOrDefaultAsync(ct) ?? SubscriptionRules.Currency;
        var payment = new SubscriptionPayment
        {
            TenantID = request.TenantId,
            Amount = request.Amount,
            CurrencyCode = currency,
            Method = request.Method,
            Reference = reference,
            PayerNumber = string.IsNullOrWhiteSpace(request.PayerNumber) ? null : request.PayerNumber.Trim(),
            Cycle = request.Cycle,
            RecordedByAdminId = _admin.AdminId,
        };
        var before = PaymentPeriods.Confirm(payment, subscription, _admin.AdminId, _clock.GetUtcNow().UtcDateTime);
        await _payments.AddAsync(payment, ct);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PaymentRecorded, _admin, request.TenantId, payment.Id,
            new AuditNote(null, AuditNote.Clean(request.Note), SubscriptionLookups.Iso(before), SubscriptionLookups.Iso(payment.PeriodTo))), ct);
        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // Another payment took the reference at the same moment: say so rather than 409.
            _uow.DiscardChanges();
            if (await _payments.Query().ReferenceTakenAsync(request.Method, reference, ct)) throw PaymentRows.ReferenceUsed(reference);
            throw;
        }

        _logger.LogInformation("Admin {AdminId} recorded payment {PaymentId} for tenant {TenantId}; period ends {End:O}",
            _admin.AdminId, payment.Id, payment.TenantID, payment.PeriodTo);
        // After the save: an email that fails never undoes the decision.
        await _emails.TellShopAsync(_users.Query(), _shops.Query(), payment, ct);
        return await _payments.Query().RowAsync(payment.Id, ct);
    }
}
