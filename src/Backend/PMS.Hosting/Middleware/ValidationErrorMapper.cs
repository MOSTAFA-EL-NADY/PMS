using System.Text.RegularExpressions;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PMS.SharedKernel.Common;

namespace PMS.Hosting.Middleware;

/// <summary>
/// Turns validation failures into translatable <see cref="ApiError"/>s. Rules that set
/// <c>WithErrorCode(ErrorCodes.X)</c> keep their code; FluentValidation's built-in validators
/// ("NotEmptyValidator", ...) are mapped onto the generic <see cref="ErrorCodes.Validation"/> set.
/// </summary>
public static class ValidationErrorMapper
{
    private static readonly Dictionary<string, string> BuiltInCodes = new()
    {
        ["NotEmptyValidator"] = ErrorCodes.Validation.Required,
        ["NotNullValidator"] = ErrorCodes.Validation.Required,
        ["EmptyValidator"] = ErrorCodes.Validation.MustBeEmpty,
        ["NullValidator"] = ErrorCodes.Validation.MustBeEmpty,
        ["MaximumLengthValidator"] = ErrorCodes.Validation.MaxLength,
        ["MinimumLengthValidator"] = ErrorCodes.Validation.MinLength,
        ["ExactLengthValidator"] = ErrorCodes.Validation.ExactLength,
        ["LengthValidator"] = ErrorCodes.Validation.LengthRange,
        ["EmailValidator"] = ErrorCodes.Validation.Email,
        ["GreaterThanValidator"] = ErrorCodes.Validation.GreaterThan,
        ["GreaterThanOrEqualValidator"] = ErrorCodes.Validation.GreaterThanOrEqual,
        ["LessThanValidator"] = ErrorCodes.Validation.LessThan,
        ["LessThanOrEqualValidator"] = ErrorCodes.Validation.LessThanOrEqual,
        ["EqualValidator"] = ErrorCodes.Validation.Equal,
        ["NotEqualValidator"] = ErrorCodes.Validation.NotEqual,
        ["InclusiveBetweenValidator"] = ErrorCodes.Validation.Between,
        ["ExclusiveBetweenValidator"] = ErrorCodes.Validation.Between,
        ["EnumValidator"] = ErrorCodes.Validation.InvalidOption,
        ["StringEnumValidator"] = ErrorCodes.Validation.InvalidOption,
        ["RegularExpressionValidator"] = ErrorCodes.Validation.InvalidFormat,
        ["CreditCardValidator"] = ErrorCodes.Validation.InvalidFormat,
        ["ScalePrecisionValidator"] = ErrorCodes.Validation.Precision,
        ["PrecisionScaleValidator"] = ErrorCodes.Validation.Precision,
    };

    // Placeholders that are either the field itself (sent as Field) or user input we shouldn't echo
    // back (e.g. a password). Everything else (MaxLength, ComparisonValue, From, To...) becomes a param.
    private static readonly HashSet<string> ExcludedPlaceholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "PropertyName", "PropertyValue", "PropertyPath", "CollectionIndex"
    };

    public static IReadOnlyList<ApiError> Map(IEnumerable<ValidationFailure> failures)
        => failures.Select(Map).ToList();

    public static ApiError Map(ValidationFailure failure)
    {
        var code = failure.ErrorCode is { } c && c.Contains('.')
            ? c
            : BuiltInCodes.GetValueOrDefault(failure.ErrorCode ?? string.Empty, ErrorCodes.Validation.Invalid);

        var parameters = new Dictionary<string, object?>();
        if (failure.FormattedMessagePlaceholderValues is { } placeholders)
            foreach (var (key, value) in placeholders)
                if (!ExcludedPlaceholders.Contains(key))
                    parameters[CamelCase(key)] = value;

        // Rules attach extra interpolation values via .WithState(_ => new Dictionary<string, object?> {...}).
        if (failure.CustomState is IReadOnlyDictionary<string, object?> state)
            foreach (var (key, value) in state)
                parameters[key] = value;

        return new ApiError
        {
            Code = code,
            DevMessage = failure.ErrorMessage,
            Field = ToFieldPath(failure.PropertyName),
            Params = parameters.Count == 0 ? null : parameters
        };
    }

    /// <summary>Model-binding failures (malformed JSON, wrong types) — rejected before any validator runs.</summary>
    public static IReadOnlyList<ApiError> Map(ModelStateDictionary modelState)
        => modelState
            .Where(e => e.Value is { Errors.Count: > 0 })
            .SelectMany(e => e.Value!.Errors.Select(err => new ApiError
            {
                Code = ErrorCodes.Common.MalformedRequest,
                DevMessage = string.IsNullOrEmpty(err.ErrorMessage) ? "The request body is invalid." : err.ErrorMessage,
                Field = ToFieldPath(e.Key.TrimStart('$', '.'))
            }))
            .ToList();

    /// <summary>"Request.Variants[0].Sku" → "variants[0].sku" — matches the JSON the client sent.</summary>
    private static string? ToFieldPath(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName)) return null;

        var path = Regex.Replace(propertyName, @"^Request\.", string.Empty);
        return string.Join('.', path.Split('.').Select(CamelCase));
    }

    private static string CamelCase(string segment)
        => segment.Length == 0 || char.IsLower(segment[0])
            ? segment
            : char.ToLowerInvariant(segment[0]) + segment[1..];
}
