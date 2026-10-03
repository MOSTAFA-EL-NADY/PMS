namespace PMS.SharedKernel.Common;

/// <summary>
/// One failure in an <see cref="ApiResponse{T}"/>. The frontend resolves <see cref="Code"/> (plus
/// <see cref="Params"/> for interpolation) into the user's language; <see cref="DevMessage"/> is
/// English for logs, Swagger and debugging only and must never be shown to end users.
/// </summary>
public class ApiError
{
    /// <summary>Stable translation key, e.g. <c>PRODUCT.SKU_TAKEN</c>. See <see cref="ErrorCodes"/>.</summary>
    public string Code { get; set; } = ErrorCodes.Common.Unexpected;

    public string DevMessage { get; set; } = string.Empty;

    /// <summary>camelCase request path of the offending field (validation errors only), e.g. <c>variants[0].sku</c>.</summary>
    public string? Field { get; set; }

    /// <summary>Values to interpolate into the translated message. Keys are camelCase.</summary>
    public IReadOnlyDictionary<string, object?>? Params { get; set; }
}
