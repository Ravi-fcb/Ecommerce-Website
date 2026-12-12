using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title) = exception switch
        {
            KeyNotFoundException => (HttpStatusCode.NotFound, "Resource not found"),
            UnauthorizedAccessException => (HttpStatusCode.Unauthorized, "Unauthorized"),
            DbUpdateConcurrencyException => (HttpStatusCode.Conflict, "Conflict"),
            DbUpdateException => (HttpStatusCode.Conflict, "Data conflict"),
            TimeoutException => (HttpStatusCode.GatewayTimeout, "Gateway timeout"),
            BadHttpRequestException => (HttpStatusCode.BadRequest, "Bad request"),
            InvalidOperationException => (HttpStatusCode.BadRequest, "Invalid operation"),
            ArgumentException => (HttpStatusCode.BadRequest, "Bad request"),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred")
        };

        var safeMessage = !_env.IsDevelopment() && statusCode == HttpStatusCode.InternalServerError
            ? "An unexpected error occurred. Please try again later."
            : (!_env.IsDevelopment() && exception is DbUpdateException
                ? "The request conflicts with existing data or database constraints."
                : exception.Message);

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        var payload = new
        {
            status = (int)statusCode,
            title,
            message = safeMessage,
            detail = _env.IsDevelopment() && statusCode == HttpStatusCode.InternalServerError
                ? exception.StackTrace
                : null,
            traceId = context.TraceIdentifier
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
