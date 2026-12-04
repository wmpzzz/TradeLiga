namespace TradeLiga.Models;

public record SearchProduct(int Id, string Title, string? Game, decimal Price, string? Image);
public record SearchSuggestions(List<CatalogGame> Categories, List<SearchProduct> Products);
