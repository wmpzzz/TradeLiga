using System.ComponentModel.DataAnnotations;

namespace TradeLiga.Models;

public class Review
{
    [Key]
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int Rating { get; set; }
    [MaxLength(1000)]
    public string Comment { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public record SellerReview(string Nickname, string Title, int Rating, string Comment, DateTime CreatedAtUtc);
public record SellerReviews(string SellerId, int Count, double Average, List<SellerReview> Items,
    bool Preview, int Page, int Pages, int LotPage);
