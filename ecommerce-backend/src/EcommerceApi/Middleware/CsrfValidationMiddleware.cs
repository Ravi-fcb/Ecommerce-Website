using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EcommerceApi.Controllers;

namespace EcommerceApi.Middleware;

public class CsrfValidationMiddleware
{
    private static readonly HashSet<string> UnsafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private static readonly string[] ExemptPaths =
    {
        "/api/payments/razorpay/webhook",
        "/api/auth/login",
        "/api/auth/admin/login",
        "/api/auth/register"
    };

    private readonly RequestDelegate _next;

    public CsrfValidationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (UnsafeMethods.Contains(context.Request.Method))
        {
            var path = context.Request.Path.Value ?? string.Empty;
            var isExempt = ExemptPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase));

            if (!isExempt)
            {
                var hasBearerHeader = context.Request.Headers.Authorization
                    .Any(h => !string.IsNullOrWhiteSpace(h) && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase));

                var usesAuthCookie =
                    context.Request.Cookies.ContainsKey(AuthController.AccessTokenCookieName) ||
                    (path.StartsWith("/api/auth/refresh", StringComparison.OrdinalIgnoreCase) &&
                     context.Request.Cookies.ContainsKey(AuthController.RefreshTokenCookieName));

                // Enforce double-submit CSRF token whenever cookie-based auth is used
                if (!hasBearerHeader && usesAuthCookie)
                {
                    var cookieToken = context.Request.Cookies[AuthController.CsrfCookieName];
                    var headerToken = context.Request.Headers["X-XSRF-TOKEN"].FirstOrDefault();

                    if (!ConstantTimeEquals(cookieToken, headerToken))
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        context.Response.ContentType = "application/json";
                        await context.Response.WriteAsync(JsonSerializer.Serialize(new
                        {
                            status = 403,
                            title = "CSRF validation failed",
                            message = "Missing or invalid CSRF token."
                        }));
                        return;
                    }
                }
            }
        }

        await _next(context);
    }

    private static bool ConstantTimeEquals(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return false;

        var bytesA = Encoding.UTF8.GetBytes(a);
        var bytesB = Encoding.UTF8.GetBytes(b);
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }
}
