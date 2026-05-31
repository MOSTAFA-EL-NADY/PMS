namespace PMS.SharedKernel.Common;

/// <summary>
/// Unified API envelope returned by every endpoint.
/// </summary>
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Error { get; set; }
    public IReadOnlyList<string>? Errors { get; set; }

    public static ApiResponse<T> Ok(T data) => new() { Success = true, Data = data };
    public static ApiResponse<T> Fail(string error, IReadOnlyList<string>? errors = null)
        => new() { Success = false, Error = error, Errors = errors };
}
