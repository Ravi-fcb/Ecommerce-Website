using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Models;

public class RevokedToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(100)]
    public string Jti { get; set; } = string.Empty;

    public Guid UserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime RevokedAt { get; set; } = DateTime.UtcNow;
}
