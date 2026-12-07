namespace TradeLiga.Models;

public record OrderHistory(List<Order> Orders, OrderStatus? Status, string? Search, int Page, int Pages);
