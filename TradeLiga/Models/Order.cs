using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace TradeLiga.Models;

public enum OrderStatus
{
    [Display(Name = "Новый")]
    New,
    [Display(Name = "Выполнен")]
    Completed,
    [Display(Name = "Отменён")]
    Cancelled,
    [Display(Name = "Ожидает подтверждения покупателя")]
    Delivered
}

[Index(nameof(BuyerId), nameof(PurchaseToken), IsUnique = true)]
public class Order
{
    public int Id { get; set; }

    public Review? Review { get; set; }
    public int LotId { get; set; }
    public Lot Lot { get; set; } = null!;

    public string BuyerId { get; set; } = string.Empty;

    public Guid? PurchaseToken { get; set; }

    // Orders placed before balance payments were introduced have no reserved amount.
    [Precision(12, 2)]
    public decimal? PaidAmount { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.New;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
