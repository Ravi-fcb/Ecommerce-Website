using System.Security.Claims;

namespace EcommerceApi.Configuration;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(id, out var guid))
            throw new UnauthorizedAccessException("Invalid user token.");
        return guid;
    }
}
