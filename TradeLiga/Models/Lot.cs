using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

public enum LotStatus
{
    [Display(Name = "На проверке")]
    Pending,
    [Display(Name = "Одобрен")]
    Approved,
    [Display(Name = "Отклонён")]
    Rejected,
    [Display(Name = "Снят с продажи")]
    Withdrawn
}

public class Lot
{
    public int Id { get; set; }

    [Timestamp]
    public uint Version { get; set; }

    [Required]
    [StringLength(100)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 1000000)]
    [Precision(12, 2)]
    public decimal Price { get; set; }

    [Required]
    public string SellerId { get; set; } = string.Empty;

    public int PhotoCount { get; set; }
    public List<LotPhoto> Photos { get; set; } = [];

    public LotStatus Status { get; set; } = LotStatus.Pending;

    [StringLength(500)]
    public string? RejectionReason { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
