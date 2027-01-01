using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Common.Accounts;

/// <summary>The pause after too many failed sign-ins, shared by the password and the code steps.</summary>
public static class AdminSignIns
{
    public static bool IsLocked(this PlatformAdmin admin, DateTime now) => admin.LockedUntil is { } until && until > now;

    /// <summary>Refuses sign-in while paused, with the minutes left.</summary>
    public static void EnsureNotLocked(this PlatformAdmin admin, DateTime now)
    {
        if (admin.IsLocked(now))
            throw new BusinessRuleException(ErrorCodes.Platform.AccountLocked, "Too many failed sign-ins; try again later.",
                ("minutes", (int)Math.Ceiling((admin.LockedUntil!.Value - now).TotalMinutes)));
    }

    /// <summary>Counts a wrong password or code; the <see cref="AdminAccountRules.MaxFailedSignIns"/>th one pauses sign-in.</summary>
    public static void RecordFailure(this PlatformAdmin admin, DateTime now)
    {
        admin.FailedSignIns++;
        if (admin.FailedSignIns < AdminAccountRules.MaxFailedSignIns) return;
        admin.LockedUntil = now.AddMinutes(AdminAccountRules.LockoutMinutes);
        admin.FailedSignIns = 0;
    }

    /// <summary>A complete sign-in (password and code): the failure count starts over.</summary>
    public static void RecordSuccess(this PlatformAdmin admin, DateTime now)
    {
        admin.FailedSignIns = 0;
        admin.LockedUntil = null;
        admin.LastLoginAt = now;
    }
}
