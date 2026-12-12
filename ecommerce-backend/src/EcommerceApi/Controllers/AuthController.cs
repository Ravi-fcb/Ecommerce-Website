using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Auth;
using EcommerceApi.DTOs.Common;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EcommerceApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    public const string AccessTokenCookieName = "nexcart_access";
    public const string RefreshTokenCookieName = "nexcart_refresh";
    public const string CsrfCookieName = "XSRF-TOKEN";

    private readonly IAuthService _authService;
    private readonly IHostEnvironment _env;
    private readonly IConfiguration _configuration;

    public AuthController(
        IAuthService authService,
        IHostEnvironment env,
        IConfiguration configuration)
    {
        _authService = authService;
        _env = env;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpGet("csrf")]
    public ActionResult<object> GetCsrfToken()
    {
        var token = EnsureCsrfCookie();
        return Ok(new { message = "CSRF token issued.", csrfToken = token });
    }

    [EnableRateLimiting("AuthPolicy")]
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        var result = await _authService.RegisterAsync(request);
        SetAuthCookies(result);
        return CreatedAtAction(nameof(GetMe), result);
    }

    [EnableRateLimiting("AuthPolicy")]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request, requireAdmin: false);
        SetAuthCookies(result);
        return Ok(result);
    }

    [EnableRateLimiting("AuthPolicy")]
    [HttpPost("admin/login")]
    public async Task<ActionResult<AuthResponse>> AdminLogin([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request, requireAdmin: true);
        SetAuthCookies(result);
        return Ok(result);
    }

    [EnableRateLimiting("AuthPolicy")]
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest? request)
    {
        var refreshToken = Request.Cookies[RefreshTokenCookieName];
        if (string.IsNullOrWhiteSpace(refreshToken))
            refreshToken = request?.RefreshToken;

        var result = await _authService.RefreshTokenAsync(refreshToken ?? string.Empty);
        SetAuthCookies(result);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<ActionResult<ApiMessageResponse>> Logout([FromBody] RefreshTokenRequest? request = null)
    {
        Guid? userId = null;
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var parsed))
            userId = parsed;

        var jti = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        DateTime? exp = null;
        var expClaim = User.FindFirstValue(JwtRegisteredClaimNames.Exp);
        if (long.TryParse(expClaim, out var expUnix))
            exp = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;

        var refreshToken = Request.Cookies[RefreshTokenCookieName];
        if (string.IsNullOrWhiteSpace(refreshToken))
            refreshToken = request?.RefreshToken;

        await _authService.LogoutAsync(userId, jti, exp, refreshToken);
        ClearAuthCookies();
        return Ok(new ApiMessageResponse { Message = "Signed out successfully." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetMe()
    {
        EnsureCsrfCookie();
        return Ok(await _authService.GetCurrentUserAsync(User.GetUserId()));
    }

    private void SetAuthCookies(AuthResponse auth)
    {
        var sameSite = ResolveSameSiteMode();
        var isSecure = ResolveCookieSecure(sameSite);

        Response.Cookies.Append(AccessTokenCookieName, auth.Token, new CookieOptions
        {
            HttpOnly = true,
            Secure = isSecure,
            SameSite = sameSite,
            Path = "/",
            Expires = auth.ExpiresAt
        });

        if (!string.IsNullOrWhiteSpace(auth.RefreshToken) && auth.RefreshTokenExpiresAt.HasValue)
        {
            Response.Cookies.Append(RefreshTokenCookieName, auth.RefreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = isSecure,
                SameSite = sameSite,
                Path = "/api/auth",
                Expires = auth.RefreshTokenExpiresAt.Value
            });
        }

        IssueNewCsrfCookie(isSecure, sameSite);
    }

    private void ClearAuthCookies()
    {
        var sameSite = ResolveSameSiteMode();
        var isSecure = ResolveCookieSecure(sameSite);

        Response.Cookies.Delete(AccessTokenCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = isSecure,
            SameSite = sameSite,
            Path = "/"
        });
        Response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = isSecure,
            SameSite = sameSite,
            Path = "/api/auth"
        });
        Response.Cookies.Delete(CsrfCookieName, new CookieOptions
        {
            HttpOnly = false,
            Secure = isSecure,
            SameSite = sameSite,
            Path = "/"
        });
    }

    private string EnsureCsrfCookie()
    {
        var existing = Request.Cookies[CsrfCookieName];
        if (!string.IsNullOrWhiteSpace(existing))
        {
            Response.Headers["X-CSRF-TOKEN"] = existing;
            return existing;
        }

        var sameSite = ResolveSameSiteMode();
        return IssueNewCsrfCookie(ResolveCookieSecure(sameSite), sameSite);
    }

    private string IssueNewCsrfCookie(bool isSecure, SameSiteMode sameSite)
    {
        var csrfToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        Response.Cookies.Append(CsrfCookieName, csrfToken, new CookieOptions
        {
            HttpOnly = false,
            Secure = isSecure,
            SameSite = sameSite,
            Path = "/"
        });
        Response.Headers["X-CSRF-TOKEN"] = csrfToken;
        return csrfToken;
    }

    private bool ResolveCookieSecure(SameSiteMode sameSite)
    {
        return sameSite == SameSiteMode.None || Request.IsHttps || !_env.IsDevelopment();
    }

    private SameSiteMode ResolveSameSiteMode()
    {
        var configured = _configuration["Auth:CookieSameSite"];
        if (Enum.TryParse<SameSiteMode>(configured, true, out var mode))
            return mode;
        return SameSiteMode.Lax;
    }
}
