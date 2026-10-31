namespace PMS.Domain.Enums;

/// <summary>
/// State of a returned item, sent to the UI as a camelCase code (`returns.conditions.good` …).
/// Append new values to keep stored ints stable.
/// </summary>
public enum ReturnCondition
{
    Good,
    LikeNew,
    Damaged,
    Poor
}
