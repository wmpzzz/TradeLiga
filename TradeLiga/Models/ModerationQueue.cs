namespace TradeLiga.Models;

public record ModerationItem(Lot Lot, string? SellerName);

public record ModerationQueue(List<ModerationItem> Items, LotStatus Status, string? SellerId, int Page, int Pages);
