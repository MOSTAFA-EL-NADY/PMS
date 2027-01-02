using System.Linq.Expressions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.Common;

public static class SubscriptionPaymentRows
{
    /// <summary>A payment as the shop sees it (no admin ids).</summary>
    public static readonly Expression<Func<SubscriptionPayment, SubscriptionPaymentDto>> ToDto = p => new SubscriptionPaymentDto
    {
        Id = p.Id,
        Method = p.Method,
        Amount = p.Amount,
        CurrencyCode = p.CurrencyCode,
        Cycle = p.Cycle,
        Reference = p.Reference,
        PayerNumber = p.PayerNumber,
        Status = p.Status,
        ReportedAt = p.CreatedAt,
        DecidedAt = p.DecidedAt,
        PeriodTo = p.PeriodTo,
        RejectReason = p.RejectReason,
        RecordedByPms = p.RecordedByAdminId != null,
    };
}
