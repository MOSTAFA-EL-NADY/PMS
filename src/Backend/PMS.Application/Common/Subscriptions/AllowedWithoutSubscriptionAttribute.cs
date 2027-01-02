namespace PMS.Application.Common.Subscriptions;

/// <summary>
/// The request still runs when the shop's subscription has expired (web edition): what the renewal
/// and support page needs (the user, the subscription, the user's own password and language), the
/// browser's error reports, and offline sales that were made before it expired (money that was taken
/// and goods that left). The list is fixed in <c>SubscriptionAccessTests</c>, so any addition shows
/// in review. Anonymous requests always run.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowedWithoutSubscriptionAttribute : Attribute;
