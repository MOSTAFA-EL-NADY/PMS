namespace PMS.SharedKernel.Common;

/// <summary>
/// Unified API envelope returned by every endpoint. On failure the API never sends user-facing
/// text: each <see cref="ApiError"/> carries a stable <c>Code</c> the frontend translates.
/// </summary>
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public IReadOnlyList<ApiError>? Errors { get; set; }

    /// <summary>
    /// On a failure: the request's correlation id (also the <c>X-Correlation-Id</c> header), the
    /// reference a user can quote so the log lines of that request are found. Never sent on success.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; set; }

    /// <summary>The same response with <see cref="TraceId"/> set.</summary>
    public ApiResponse<T> WithTraceId(string? traceId)
    {
        TraceId = traceId;
        return this;
    }

    public static ApiResponse<T> Ok(T data) => new() { Success = true, Data = data };

    public static ApiResponse<T> Fail(IReadOnlyList<ApiError> errors)
        => new() { Success = false, Errors = errors };

    public static ApiResponse<T> Fail(string code, string devMessage)
        => Fail(new[] { new ApiError { Code = code, DevMessage = devMessage } });
}
