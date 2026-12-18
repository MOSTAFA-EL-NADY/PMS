using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Api.Middleware;

/// <summary>
/// Centralized exception handling → unified ApiResponse with translatable error codes.
/// Never leaks stack traces or raw exception text: unknown failures become COMMON.UNEXPECTED.
/// </summary>
public class ExceptionHandlingMiddleware
{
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
        catch (ValidationException ex)
        {
            _logger.LogWarning(ex, "Validation failed");
            await WriteAsync(context, StatusCodes.Status400BadRequest,
                ApiResponse<object>.Fail(ValidationErrorMapper.Map(ex.Errors)));
        }
        catch (NotFoundException ex)
        {
            _logger.LogWarning(ex, "Resource not found: {Code}", ex.Code);
            await WriteAsync(context, StatusCodes.Status404NotFound, ToResponse(ex));
        }
        catch (ForbiddenException ex)
        {
            _logger.LogWarning(ex, "Forbidden: {Code}", ex.Code);
            await WriteAsync(context, StatusCodes.Status403Forbidden, ToResponse(ex));
        }
        catch (UnauthorizedException ex)
        {
            _logger.LogWarning(ex, "Unauthorized: {Code}", ex.Code);
            await WriteAsync(context, StatusCodes.Status401Unauthorized, ToResponse(ex));
        }
        catch (BusinessRuleException ex)
        {
            _logger.LogWarning(ex, "Business rule violation: {Code}", ex.Code);
            await WriteAsync(context, StatusCodes.Status400BadRequest, ToResponse(ex));
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain rule violation: {Code}", ex.Code);
            await WriteAsync(context, StatusCodes.Status400BadRequest,
                ApiResponse<object>.Fail(new[] { new ApiError { Code = ex.Code, DevMessage = ex.Message, Params = ex.Params } }));
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict");
            await WriteAsync(context, StatusCodes.Status409Conflict, ApiResponse<object>.Fail(
                ErrorCodes.Common.ConcurrencyConflict, "The record was changed by someone else. Reload and try again."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await WriteAsync(context, StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail(ErrorCodes.Common.Unexpected, "An unexpected error occurred."));
        }
    }

    private static ApiResponse<object> ToResponse(AppException ex)
        => ApiResponse<object>.Fail(new[] { new ApiError { Code = ex.Code, DevMessage = ex.Message, Params = ex.Params } });

    private static async Task WriteAsync(HttpContext context, int statusCode, object body)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        await context.Response.WriteAsync(json);
    }
}
