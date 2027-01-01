using System.Data.Common;
using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Hosting.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Hosting.Middleware;

/// <summary>
/// Centralized exception handling → unified ApiResponse with translatable error codes.
/// Never leaks stack traces or raw exception text: unknown failures become COMMON.UNEXPECTED.
/// Every error response carries the request's correlation id as <c>traceId</c>.
/// </summary>
public class ExceptionHandlingMiddleware
{
    /// <summary>PostgreSQL's unique_violation.</summary>
    private const string UniqueViolation = "23505";

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            // Outside the authentication step, so the tenant and user are added here.
            using (_logger.BeginScope(RequestLogContext.For(context)))
                await HandleAsync(context, ex);
        }
    }

    /// <summary>
    /// Expected refusals (validation, business rules, not found) are Information with their code
    /// only: no stack trace, and no message or params, which can hold what the user typed (a
    /// customer's phone or email). Security refusals are Warning with the client address. Only
    /// a failure nobody expected is an Error, with its stack trace.
    /// </summary>
    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        switch (exception)
        {
            case ValidationException ex:
                _logger.LogInformation("Validation failed: {ErrorCodes} on {Fields}",
                    ex.Errors.Select(e => e.ErrorCode).Distinct().ToArray(),
                    ex.Errors.Select(e => e.PropertyName).Distinct().ToArray());
                await WriteAsync(context, StatusCodes.Status400BadRequest,
                    ApiResponse<object>.Fail(ValidationErrorMapper.Map(ex.Errors)));
                break;
            case NotFoundException ex:
                _logger.LogInformation("Not found: {ErrorCode}", ex.Code);
                await WriteAsync(context, StatusCodes.Status404NotFound, ToResponse(ex));
                break;
            case ForbiddenException ex:
                _logger.LogWarning("Forbidden: {ErrorCode}, needs {Permission}, from {ClientIp}",
                    ex.Code, ex.Params?.GetValueOrDefault(PermissionParam), ClientIp(context));
                await WriteAsync(context, StatusCodes.Status403Forbidden, ToResponse(ex));
                break;
            case UnauthorizedException ex:
                _logger.LogWarning("Unauthorized: {ErrorCode} from {ClientIp}", ex.Code, ClientIp(context));
                await WriteAsync(context, StatusCodes.Status401Unauthorized, ToResponse(ex));
                break;
            case BusinessRuleException ex when SecurityCodes.Contains(ex.Code):
                _logger.LogWarning("Sign-in refused: {ErrorCode} from {ClientIp}", ex.Code, ClientIp(context));
                await WriteAsync(context, StatusCodes.Status400BadRequest, ToResponse(ex));
                break;
            case BusinessRuleException ex:
                _logger.LogInformation("Business rule: {ErrorCode}", ex.Code);
                await WriteAsync(context, StatusCodes.Status400BadRequest, ToResponse(ex));
                break;
            case DomainException ex:
                _logger.LogInformation("Domain rule: {ErrorCode}", ex.Code);
                await WriteAsync(context, StatusCodes.Status400BadRequest,
                    ApiResponse<object>.Fail(new[] { new ApiError { Code = ex.Code, DevMessage = ex.Message, Params = ex.Params } }));
                break;
            case DbUpdateConcurrencyException:
                _logger.LogWarning("Concurrency conflict: {ErrorCode}", ErrorCodes.Common.ConcurrencyConflict);
                await WriteAsync(context, StatusCodes.Status409Conflict, ApiResponse<object>.Fail(
                    ErrorCodes.Common.ConcurrencyConflict, "The record was changed by someone else. Reload and try again."));
                break;
            case DbUpdateException { InnerException: DbException { SqlState: UniqueViolation } }:
                // Two saves at the same moment, and a unique index refused the second one (B08, B13).
                // The handlers that can name the value do; whatever is left is a clash, not a failure.
                _logger.LogInformation("Duplicate refused: {ErrorCode}", ErrorCodes.Common.Duplicate);
                await WriteAsync(context, StatusCodes.Status409Conflict, ApiResponse<object>.Fail(
                    ErrorCodes.Common.Duplicate, "Another save made at the same moment holds this value. Try again."));
                break;
            case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                // The client went away (closed the tab, lost the network): nothing to answer, nothing broke.
                _logger.LogInformation("Request cancelled by the client");
                break;
            default:
                _logger.LogError(exception, "Unhandled exception");
                await WriteAsync(context, StatusCodes.Status500InternalServerError,
                    ApiResponse<object>.Fail(ErrorCodes.Common.Unexpected, "An unexpected error occurred."));
                break;
        }
    }

    private const string PermissionParam = "permission";

    /// <summary>Refusals worth a warning: someone may be guessing passwords or reset links.</summary>
    private static readonly HashSet<string> SecurityCodes = new(StringComparer.Ordinal)
    {
        ErrorCodes.Auth.InvalidCredentials, ErrorCodes.Auth.InvalidToken,
        ErrorCodes.Auth.ResetTokenInvalid, ErrorCodes.Auth.WrongPassword,
    };

    private static string? ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString();

    private static ApiResponse<object> ToResponse(AppException ex)
        => ApiResponse<object>.Fail(new[] { new ApiError { Code = ex.Code, DevMessage = ex.Message, Params = ex.Params } });

    private static async Task WriteAsync(HttpContext context, int statusCode, ApiResponse<object> body)
    {
        if (context.Response.HasStarted) return;
        body.TraceId = context.TraceIdentifier;
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        await context.Response.WriteAsync(json);
    }
}
