using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

public enum WalletKind { Deposit, Withdrawal }
public enum WalletStatus { Pending, Completed, Declined }

[Index(nameof(UserId), nameof(CreatedAtUtc))]
[Index(nameof(Status), nameof(CreatedAtUtc))]
public class WalletRequest
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public WalletKind Kind { get; set; }
    [Precision(12, 2)] public decimal Amount { get; set; }
    public WalletStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewedById { get; set; }

    public string OperationName => Kind == WalletKind.Deposit ? "Пополнение" : "Вывод";
    public string StatusName => Status switch
    {
        WalletStatus.Pending => "На рассмотрении",
        WalletStatus.Completed => "Подтверждена",
        _ => "Отклонена"
    };
}

public record WalletPage(decimal Balance, List<WalletRequest> Recent);
