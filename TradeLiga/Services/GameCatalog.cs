using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Services;

public sealed class GameCatalog(ApplicationDbContext db)
{
    private static readonly CatalogGame[] BuiltIn =
    [
        new("Dota 2", "dota-2", Description: "Две команды по пять героев защищают свои крепости. Выбор способностей, предметов и момента для атаки решает исход матча.", Genre: "MOBA", Developer: "Valve", ReleasedOn: new(2013, 7, 9)),
        new("Factorio", "factorio", Description: "Из первых буров и печей вырастает автоматизированная фабрика. Игрок прокладывает конвейеры, налаживает железнодорожные поставки и защищает производство.", Genre: "Автоматизация, стратегия", Developer: "Wube Software", ReleasedOn: new(2020, 8, 14)),
        new("Minecraft", "minecraft", Description: "Мир из блоков можно перестраивать в одиночку или вместе с друзьями. В выживании игроки добывают ресурсы и создают инструменты, а в творческом режиме строят без ограничений по материалам.", Genre: "Песочница, выживание", Developer: "Mojang Studios", ReleasedOn: new(2011, 11, 18)),
        new("Rocket League", "rocket-league", Description: "Футбол на машинах с ракетными ускорителями. Игроки разгоняются по арене, взлетают за мячом и разыгрывают передачи, чтобы забить гол.", Genre: "Спорт, аркада", Developer: "Psyonix", ReleasedOn: new(2015, 7, 7)),
        new("Stardew Valley", "stardew-valley", Description: "В долине Стардью игрок восстанавливает старую ферму. Времена года задают ритм посевам и сбору урожая, а за пределами фермы ждут рыбалка, шахты и знакомства с жителями.", Genre: "Симулятор фермы, ролевая игра", Developer: "ConcernedApe", ReleasedOn: new(2016, 2, 26)),
        new("Terraria", "terraria", Description: "Двумерная песочница с пещерами, сокровищами и боссами. Из добытых материалов игрок создаёт снаряжение и строит дома для жителей своего мира.", Genre: "Песочница, приключение", Developer: "Re-Logic", ReleasedOn: new(2011, 5, 16))
    ];
    private Dictionary<string, CatalogGame>? games;
    private bool? hasCategoryTable;
    private bool? hasProfiles;

    public async Task<bool> CanWriteProfilesAsync(CancellationToken token = default) =>
        hasProfiles ??= await db.Database.SqlQuery<bool>($"""
            SELECT COUNT(*) = 4 AS "Value" FROM pg_attribute
            WHERE attrelid = to_regclass('"GameCategories"') AND NOT attisdropped
            AND attname IN ('Description', 'Genre', 'Developer', 'ReleasedOn')
            """).SingleAsync(token);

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
            var uploaded = await CanWriteProfilesAsync(cancellationToken)
                ? await db.GameCategories.Select(c => new CatalogGame(c.Name, null, c.Id, c.Description,
                    c.Genre, c.Developer, c.ReleasedOn, c.Cover.Length > 0)).ToListAsync(cancellationToken)
                : await db.GameCategories.Select(c => new CatalogGame(c.Name, null, c.Id, null,
                    null, null, null, c.Cover.Length > 0)).ToListAsync(cancellationToken);
            foreach (var category in uploaded)
                result[category.Name] = category with { Artwork = result.GetValueOrDefault(category.Name)?.Artwork };
        }
        games = result;
        return games;
    }

    public async Task<List<CatalogGame>> ListAsync() =>
        (await GetAsync()).Values.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public async Task<CatalogGame?> FindAsync(string name) =>
        (await GetAsync()).GetValueOrDefault(name);

    public async Task<string?> ProposedCategoryAsync(string title)
    {
        var name = CatalogGame.FromLotTitle(title);
        return name != null && await FindAsync(name) == null ? name : null;
    }
}
