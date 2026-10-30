namespace PMS.Domain.Common;

/// <summary>
/// An entity refused an operation that would break one of its invariants (HTTP 400).
/// <see cref="Code"/> is an <c>ErrorCodes</c> value the frontend translates; the message is the
/// English dev message (logs only).
/// </summary>
public sealed class DomainException : Exception
{
    public string Code { get; }
    public IReadOnlyDictionary<string, object?>? Params { get; }

    public DomainException(string code, string devMessage, params (string Key, object? Value)[] parameters)
        : base(devMessage)
    {
        Code = code;
        Params = parameters.Length == 0 ? null : parameters.ToDictionary(p => p.Key, p => p.Value);
    }
}
