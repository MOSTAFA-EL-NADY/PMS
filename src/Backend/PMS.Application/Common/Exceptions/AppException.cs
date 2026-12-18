namespace PMS.Application.Common.Exceptions;

/// <summary>
/// Base for expected failures. <see cref="Code"/> is an <c>ErrorCodes</c> value the frontend translates;
/// the exception message is the English dev message (logs/Swagger only).
/// </summary>
public abstract class AppException : Exception
{
    public string Code { get; }
    public IReadOnlyDictionary<string, object?>? Params { get; }

    protected AppException(string code, string devMessage, (string Key, object? Value)[] parameters)
        : base(devMessage)
    {
        Code = code;
        Params = parameters.Length == 0 ? null : parameters.ToDictionary(p => p.Key, p => p.Value);
    }
}

/// <summary>A business rule was violated (HTTP 400).</summary>
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string code, string devMessage, params (string Key, object? Value)[] parameters)
        : base(code, devMessage, parameters) { }
}

/// <summary>A referenced resource does not exist for the current tenant (HTTP 404).</summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string code, string devMessage, params (string Key, object? Value)[] parameters)
        : base(code, devMessage, parameters) { }
}

/// <summary>The signed-in user lacks the permission the request needs (HTTP 403).</summary>
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string code, string devMessage, params (string Key, object? Value)[] parameters)
        : base(code, devMessage, parameters) { }
}

/// <summary>The caller is not (or is no longer) a valid signed-in user (HTTP 401).</summary>
public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string code, string devMessage, params (string Key, object? Value)[] parameters)
        : base(code, devMessage, parameters) { }
}
