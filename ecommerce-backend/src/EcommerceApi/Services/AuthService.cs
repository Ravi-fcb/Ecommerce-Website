using EcommerceApi.Configuration;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Auth;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly JwtSettings _jwtSettings;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db,
        ITokenService tokenService,
        IOptions<JwtSettings> jwtSettings,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _tokenService = tokenService;
        _jwtSettings = jwtSettings.Value;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var existing = await _userManager.FindByEmailAsync(email);
        if (existing != null)
        {
            throw new InvalidOperationException("An account with this email already exists.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber?.Trim(),
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException(errors);
        }

        await _userManager.AddToRoleAsync(user, "Customer");
        var roles = await _userManager.GetRolesAsync(user);
        return await IssueSessionTokensAsync(user, roles);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, bool requireAdmin = false)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedAccessException("Your account has been deactivated. Please contact support.");
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
        {
            _logger.LogWarning("Account lockout triggered for user {UserId}", user.Id);
            throw new UnauthorizedAccessException("Account temporarily locked due to multiple failed login attempts. Please try again later.");
        }

        if (!signInResult.Succeeded)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        if (requireAdmin && !roles.Contains("Admin"))
        {
            throw new UnauthorizedAccessException("Administrator privileges are required.");
        }

        return await IssueSessionTokensAsync(user, roles);
    }

    public async Task<AuthResponse> RefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedAccessException("Refresh token is required.");

        var tokenHash = _tokenService.HashToken(refreshToken.Trim());
        var stored = await _db.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash);

        if (stored == null)
            throw new UnauthorizedAccessException("Invalid refresh token.");

        if (stored.RevokedAt != null)
        {
            // Reuse of a revoked refresh token indicates possible theft: revoke all active sessions
            _logger.LogWarning("Revoked refresh token reuse detected for user {UserId}", stored.UserId);
            var activeTokens = await _db.RefreshTokens
                .Where(rt => rt.UserId == stored.UserId && rt.RevokedAt == null)
                .ToListAsync();
            foreach (var t in activeTokens)
            {
                t.RevokedAt = DateTime.UtcNow;
                t.RevocationReason = "Refresh token reuse detected";
            }
            stored.User.TokenVersion += 1;
            await _db.SaveChangesAsync();
            throw new UnauthorizedAccessException("Session expired or revoked. Please sign in again.");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedAccessException("Refresh token has expired. Please sign in again.");

        if (!stored.User.IsActive)
            throw new UnauthorizedAccessException("Your account has been deactivated.");

        var roles = await _userManager.GetRolesAsync(stored.User);
        var (jwt, expiresAt, jti) = _tokenService.GenerateToken(stored.User, roles);
        var (newPlainRefresh, newRefreshHash) = _tokenService.GenerateRefreshToken();
        var refreshExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays);

        stored.RevokedAt = DateTime.UtcNow;
        stored.ReplacedByTokenHash = newRefreshHash;
        stored.RevocationReason = "Rotated";

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = stored.UserId,
            TokenHash = newRefreshHash,
            JwtId = jti,
            ExpiresAt = refreshExpiresAt,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        return new AuthResponse
        {
            Token = jwt,
            ExpiresAt = expiresAt,
            RefreshToken = newPlainRefresh,
            RefreshTokenExpiresAt = refreshExpiresAt,
            User = MapUser(stored.User, roles)
        };
    }

    public async Task LogoutAsync(Guid? userId, string? jti, DateTime? accessTokenExpiresAt, string? refreshToken)
    {
        if (!string.IsNullOrWhiteSpace(jti) && userId.HasValue)
        {
            var alreadyRevoked = await _db.RevokedTokens.AnyAsync(rt => rt.Jti == jti);
            if (!alreadyRevoked)
            {
                _db.RevokedTokens.Add(new RevokedToken
                {
                    Id = Guid.NewGuid(),
                    Jti = jti,
                    UserId = userId.Value,
                    ExpiresAt = accessTokenExpiresAt ?? DateTime.UtcNow.AddMinutes(_jwtSettings.ExpirationMinutes),
                    RevokedAt = DateTime.UtcNow
                });
            }
        }

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = _tokenService.HashToken(refreshToken.Trim());
            var stored = await _db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash);
            if (stored != null && stored.RevokedAt == null)
            {
                stored.RevokedAt = DateTime.UtcNow;
                stored.RevocationReason = "User logged out";
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");
        var roles = await _userManager.GetRolesAsync(user);
        return MapUser(user, roles);
    }

    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber?.Trim();
        user.UpdatedAt = DateTime.UtcNow;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        var roles = await _userManager.GetRolesAsync(user);
        return MapUser(user, roles);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        // Invalidate all previously issued access and refresh tokens
        user.TokenVersion += 1;
        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        var activeRefreshTokens = await _db.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync();
        foreach (var rt in activeRefreshTokens)
        {
            rt.RevokedAt = DateTime.UtcNow;
            rt.RevocationReason = "Password changed";
        }
        await _db.SaveChangesAsync();
    }

    private async Task<AuthResponse> IssueSessionTokensAsync(ApplicationUser user, IList<string> roles)
    {
        var (token, expiresAt, jti) = _tokenService.GenerateToken(user, roles);
        var (plainRefresh, refreshHash) = _tokenService.GenerateRefreshToken();
        var refreshExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenDays);

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = refreshHash,
            JwtId = jti,
            ExpiresAt = refreshExpiresAt,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        return new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            RefreshToken = plainRefresh,
            RefreshTokenExpiresAt = refreshExpiresAt,
            User = MapUser(user, roles)
        };
    }

    private static UserDto MapUser(ApplicationUser user, IList<string> roles) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email ?? string.Empty,
        PhoneNumber = user.PhoneNumber,
        ProfileImageUrl = user.ProfileImageUrl,
        Role = roles.Contains("Admin") ? "Admin" : (roles.FirstOrDefault() ?? "Customer"),
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
