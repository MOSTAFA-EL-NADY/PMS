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

    public static ApiResponse<T> Ok(T data) => new() { Success = true, Data = data };

    public static ApiResponse<T> Fail(IReadOnlyList<ApiError> errors)
        => new() { Success = false, Errors = errors };

    public static ApiResponse<T> Fail(string code, string devMessage)
        => Fail(new[] { new ApiError { Code = code, DevMessage = devMessage } });
}
