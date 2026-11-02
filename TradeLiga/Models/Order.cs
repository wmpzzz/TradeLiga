namespace TradeLiga.Models;

public enum OrderStatus
{
    New,
    Completed,
    Cancelled
}

public class Order
{
    public int Id { get; set; }

    public int LotId { get; set; }
    public Lot Lot { get; set; } = null!;

    public string BuyerId { get; set; } = string.Empty;

    public OrderStatus Status { get; set; } = OrderStatus.New;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}