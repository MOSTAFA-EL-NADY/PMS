namespace PMS.Domain.Enums;

/// <summary>
/// Why the customer brought items back. A fixed list, sent to the UI as a camelCase code
/// (`returns.reasons.wrongSize` …). Append new values to keep stored ints stable.
/// </summary>
public enum ReturnReason
{
    WrongSize,
    Defective,
    ChangedMind,
    WrongItem,
    NotAsDescribed
}
