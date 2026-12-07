using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

[Flags]
public enum SiteRole
{
    None = 0,
    Buyer = 1,
    Seller = 2,
    Moderator = 4,
    Administrator = 8
}

[Index(nameof(NormalizedEmail), IsUnique = true)]
[Index(nameof(NormalizedNickname), IsUnique = true)]
public class AppUser
{
    [Required, MaxLength(24)]
    public string Nickname { get; set; } = null!;

    [Required, MaxLength(24)]
    public string NormalizedNickname { get; set; } = null!;

    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Required, MaxLength(256), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(256)]
    public string NormalizedEmail { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public const decimal StartingBalance = 1000m;

    [Precision(18, 2)]
    public decimal DemoBalance { get; set; } = StartingBalance;

    public SiteRole Roles { get; set; } = SiteRole.Buyer;
    public Guid? SellerRequestId { get; set; }
    [MaxLength(400)] public string? SellerRequestFeedback { get; set; }
    [ConcurrencyCheck]
    public Guid? SessionStamp { get; set; }

    public bool EmailConfirmed { get; set; }
    public bool IsBlocked { get; set; }

    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntilUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
