using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.Customers.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.AdjustLoyaltyPoints;

/// <summary>
/// Adds or takes away points by hand (deactivated customers too — it is a correction). The
/// balance may go below zero. Only the balance moves: adjustments don't count toward the tier.
/// </summary>
public class AdjustLoyaltyPointsCommandHandler : IRequestHandler<AdjustLoyaltyPointsCommand, CustomerDto>
{
    private readonly IGenericRepository<Customer> _customers;
    private readonly IGenericRepository<LoyaltyTransaction> _entries;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<LoyaltySettings> _settings;
    private readonly ILoyaltyLedger _ledger;
    private readonly IUnitOfWork _uow;

    public AdjustLoyaltyPointsCommandHandler(
        IGenericRepository<Customer> customers, IGenericRepository<LoyaltyTransaction> entries,
        IGenericRepository<SalesOrder> orders, IGenericRepository<LoyaltySettings> settings,
        ILoyaltyLedger ledger, IUnitOfWork uow)
    {
        _customers = customers; _entries = entries; _orders = orders; _settings = settings; _ledger = ledger; _uow = uow;
    }

    public async Task<CustomerDto> Handle(AdjustLoyaltyPointsCommand command, CancellationToken ct)
    {
        var r = command.Request;
        if (!await _customers.Query().AnyAsync(c => c.Id == command.CustomerId, ct))
            throw new NotFoundException(ErrorCodes.Customer.NotFound, "Customer not found.");

        // Idempotent retry: the same adjustment id never applies twice.
        var known = r.Id is { } existingId && await _entries.Query().AnyAsync(t => t.Id == existingId, ct);
        if (!known)
        {
            await _uow.ExecuteInTransactionAsync(async tx =>
            {
                var entry = new LoyaltyTransaction
                {
                    CustomerId = command.CustomerId,
                    Type = LoyaltyTransactionType.Adjustment,
                    Points = r.Points,
                    UserId = command.UserId,
                    Note = r.Note.Trim()
                };
                if (r.Id is { } id) entry.Id = id;
                await _ledger.PostAsync(entry, tx);
                await _uow.SaveChangesAsync(tx);
                return entry.Id;
            }, ct);
        }

        var rules = await _settings.Query().GetRulesAsync(ct);
        return await _customers.Query().Where(c => c.Id == command.CustomerId).ToDtos(_orders.Query(), rules).FirstAsync(ct);
    }
}
