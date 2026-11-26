using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

[Index(nameof(OrderId), nameof(Id))]
[Index(nameof(OrderId), nameof(SenderId), nameof(SubmissionId), IsUnique = true)]
public class OrderMessage
{
    public const int MaxLength = 2000;
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public string SenderId { get; set; } = null!;
    public AppUser Sender { get; set; } = null!;
    public Guid SubmissionId { get; set; }
    [MaxLength(MaxLength)]
    public string Body { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public record OrderChatPage(Order Order, List<OrderMessage> Messages, bool HasEarlier, int? Before);
