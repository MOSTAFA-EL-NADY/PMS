using MediatR;
using PMS.Admin.Application.Common.Security;

namespace PMS.Admin.Application.Features.Payments.GetPaymentsSummary;

/// <summary>
/// The payments screen's figures, over every shop in the database: how many wait for a decision, and
/// what was confirmed in the last <c>SubscriptionPaymentRules.RecentDays</c> days (count and total, by currency).
/// </summary>
[PlatformAdminOnly]
public sealed record GetPaymentsSummaryQuery : IRequest<PaymentsSummaryDto>;

public sealed record PaymentsSummaryDto(int PendingCount, int RecentDays, int ConfirmedRecentCount, IReadOnlyList<PaymentTotalDto> ConfirmedRecentTotals);

public sealed record PaymentTotalDto(string CurrencyCode, decimal Amount);
