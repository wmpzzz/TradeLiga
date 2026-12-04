using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Services;

public sealed class GameCatalog(ApplicationDbContext db)
{
    private static readonly CatalogGame[] BuiltIn =
    [
        new("Dota 2", "dota-2"), new("Factorio", "factorio"), new("Minecraft", "minecraft"),
        new("Rocket League", "rocket-league"), new("Stardew Valley", "stardew-valley"), new("Terraria", "terraria")
    ];
    private Dictionary<string, CatalogGame>? games;
    private bool? hasCategoryTable;

    public async Task<bool> CanStoreCategoriesAsync(CancellationToken cancellationToken = default) =>
        hasCategoryTable ??= await db.Database
            .SqlQuery<bool>($"""SELECT to_regclass('"GameCategories"') IS NOT NULL AS "Value" """)
            .SingleAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<string, CatalogGame>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (games != null) return games;
        var result = BuiltIn.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        var legacy = await db.AvailableLots.Where(l => l.Title.IndexOf(" · ") > 0)
            .Select(l => l.Title.Substring(0, l.Title.IndexOf(" · "))).Distinct().ToListAsync(cancellationToken);
        foreach (var name in legacy) result.TryAdd(name, new(name));
        if (await CanStoreCategoriesAsync(cancellationToken))
        {
            var uploaded = await db.GameCategories.Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken);
            foreach (var category in uploaded) result[category.Name] = new(category.Name, UploadId: category.Id);
        }
        games = result;
        return games;
    }

    public async Task<List<CatalogGame>> ListAsync() =>
        (await GetAsync()).Values.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public async Task<CatalogGame?> FindAsync(string name) =>
        (await GetAsync()).GetValueOrDefault(name);
}
