using PMS.Domain.Subscriptions;

namespace PMS.Application.Common.Subscriptions;

/// <summary>The shop's subscription as the database had it for this request (read with the user, no cache).</summary>
public sealed record SubscriptionSnapshot(SubscriptionFacts Facts, string? PlanCode, string? Cycle);
