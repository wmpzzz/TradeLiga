namespace TradeLiga.Models;

public record SellerProfile(string Id, string Nickname, DateTime Joined, bool HasPhoto,
    int CompletedSales, List<Lot> Lots, int LotCount, int Page, int Pages, int ReviewPage);
