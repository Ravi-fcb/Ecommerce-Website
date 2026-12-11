using EcommerceApi.DTOs.Auth;
using EcommerceApi.Models;

namespace EcommerceApi.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt, string Jti) GenerateToken(ApplicationUser user, IList<string> roles);
    (string PlainToken, string TokenHash) GenerateRefreshToken();
    string HashToken(string plainToken);
}

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request, bool requireAdmin = false);
    Task<AuthResponse> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync(Guid? userId, string? jti, DateTime? accessTokenExpiresAt, string? refreshToken);
    Task<UserDto> GetCurrentUserAsync(Guid userId);
    Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request);
}
