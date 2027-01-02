using PMS.Admin.Application.Common.Subscriptions;

namespace PMS.Admin.Application.Features.Tenants.Common;

/// <summary>
/// A row of the shops list. <see cref="State"/> is a <c>TenantStates</c> code; <see cref="SubscriptionState"/>
/// a <c>SubscriptionStates</c> one, with the cycle and when the trial or paid period ends.
/// </summary>
public sealed record TenantListItemDto(
    Guid Id, string Name, string Slug, string State, DateTime CreatedAt,
    string? OwnerName, string? OwnerEmail, int Branches, int Users, int Products, DateTime? LastSignInAt,
    string SubscriptionState, string? Cycle, DateTime? EndsAt);

/// <summary>One shop: its details, its owner, how big it is and when it was last used.</summary>
public sealed record TenantDetailDto(
    Guid Id, string Name, string Slug, string State, DateTime CreatedAt,
    string CurrencyCode, string TimeZone, string? ContactEmail, string? ContactPhone,
    DateTime? SuspendedAt, string? SuspendReasonCode,
    string? OwnerName, string? OwnerEmail,
    int Branches, int Users, int ActiveUsers, int Products, DateTime? LastSignInAt, DateTime? LastSaleAt,
    TenantSubscriptionDto Subscription);

/// <summary>
/// One line of a shop's timeline: what an admin did (<see cref="Action"/>, a <c>PlatformAuditActions</c>
/// code), when, who, to which of its users, and the reason code and note given.
/// </summary>
/// <see cref="From"/> and <see cref="To"/> hold a subscription change's before and after: <c>plan|cycle</c>
/// codes, or ISO instants (UTC) for an end date.
public sealed record TenantEventDto(
    Guid Id, string Action, DateTime At, string? AdminName, Guid? UserId, string? UserName, string? ReasonCode, string? Note,
    string? From = null, string? To = null);

/// <summary>An admin's note on a shop.</summary>
public sealed record TenantNoteDto(Guid Id, string Text, DateTime At, string AdminName);
