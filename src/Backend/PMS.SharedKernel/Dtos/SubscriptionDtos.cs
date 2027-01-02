using PMS.SharedKernel.Common;
namespace PMS.SharedKernel.Dtos;

/// <summary>
/// Where the signed-in user's shop stands (web edition; null on the desktop), on <c>/me</c> and on
/// <c>/api/subscription</c>. Codes, instants and counts only: the apps translate and format them.
/// </summary>
public sealed class SubscriptionStatusDto
{
    /// <summary><c>trial</c>, <c>active</c>, <c>grace</c>, <c>expired</c> or <c>suspended</c>.</summary>
    public string State { get; init; } = string.Empty;
    public string? PlanCode { get; init; }
    /// <summary><c>monthly</c>, <c>yearly</c> or <c>none</c>.</summary>
    public string? Cycle { get; init; }
    /// <summary>When the trial or paid period ends (or ended), UTC; null with no end.</summary>
    public DateTime? EndsAt { get; init; }
    /// <summary>When the grace days end, UTC; null with no end.</summary>
    public DateTime? GraceEndsAt { get; init; }
    /// <summary>Whole days left: to <see cref="EndsAt"/> during a trial or a paid period, to <see cref="GraceEndsAt"/> in grace.</summary>
    public int DaysLeft { get; init; }
    /// <summary>Whether the app shows its warning bar (the end is near, or it passed and grace is running).</summary>
    public bool ShowWarning { get; init; }
}

/// <summary>A plan as a shop sees it: its names and prices (no admin-only fields).</summary>
public sealed class PlanPriceDto
{
    public string Code { get; init; } = string.Empty;
    public string NameAr { get; init; } = string.Empty;
    public string NameEn { get; init; } = string.Empty;
    public decimal? PriceMonthly { get; init; }
    public decimal? PriceYearly { get; init; }
    public string CurrencyCode { get; init; } = string.Empty;
    /// <summary>What a year costs less than twelve months, as a percentage (server-side); null without both prices.</summary>
    public decimal? YearlySavingPercent { get; init; }
}

/// <summary>The public landing page: the plans on offer, the free trial's days and PMS support (anonymous).</summary>
public sealed class PublicPlansDto
{
    public int TrialDays { get; init; }
    /// <summary>The days a shop keeps working after its trial or paid period ends.</summary>
    public int GraceDays { get; init; }
    public PagedResult<PlanPriceDto> Plans { get; init; } = new();
    public SupportInfoDto Support { get; init; } = new();
}

/// <summary>How to reach PMS support; empty fields are not set yet. Public (the suspended message, the renewal page).</summary>
public sealed class SupportInfoDto
{
    public string? Phone { get; init; }
    public string? WhatsApp { get; init; }
    public string? Email { get; init; }
}

/// <summary>Where to send money: the platform's accounts. Only for users who may manage the shop's settings.</summary>
public sealed class PaymentAccountsDto
{
    public string? InstaPay { get; init; }
    public string? VodafoneCash { get; init; }
    public string? AccountName { get; init; }
}

/// <summary>The shop's subscription page (<c>GET /api/subscription</c>).</summary>
public sealed class MySubscriptionDto
{
    public SubscriptionStatusDto Status { get; init; } = new();
    /// <summary>The shop's plan; null if it has none (made before subscriptions).</summary>
    public PlanPriceDto? Plan { get; init; }
    public SupportInfoDto Support { get; init; } = new();
    /// <summary>Null for users without <c>settings.manage</c>: paying is the owner's.</summary>
    public PaymentAccountsDto? PaymentAccounts { get; init; }
}

/// <summary>A payment the shop sent PMS, as the shop's owner sees it (<c>GET /api/subscription/payments</c>).</summary>
public sealed class SubscriptionPaymentDto
{
    public Guid Id { get; init; }
    /// <summary><c>instapay</c> or <c>vodafoneCash</c>.</summary>
    public string Method { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string CurrencyCode { get; init; } = string.Empty;
    /// <summary><c>monthly</c> or <c>yearly</c>.</summary>
    public string Cycle { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string? PayerNumber { get; init; }
    /// <summary><c>pending</c>, <c>confirmed</c> or <c>rejected</c>.</summary>
    public string Status { get; init; } = string.Empty;
    /// <summary>When it was reported (or recorded by PMS), UTC.</summary>
    public DateTime ReportedAt { get; init; }
    public DateTime? DecidedAt { get; init; }
    /// <summary>Until when the confirmation paid, UTC.</summary>
    public DateTime? PeriodTo { get; init; }
    /// <summary>Why PMS rejected it, as PMS typed it.</summary>
    public string? RejectReason { get; init; }
    /// <summary>True when PMS recorded it (the owner sent it another way), false when the shop reported it.</summary>
    public bool RecordedByPms { get; init; }
}
