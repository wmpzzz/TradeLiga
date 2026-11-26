using Microsoft.EntityFrameworkCore;
using TradeLiga.Models;

namespace TradeLiga.Data;

public static class DemoLots
{
    private sealed record Offer(string Game, string Title, decimal Price, string Description,
        LotStatus Status = LotStatus.Approved, string? RejectionReason = null);

    private static readonly Offer[] Offers =
    [
        new("Minecraft", "План стартового дома", 95m, "Чертёж дома 9×9 с послойной схемой и списком блоков."),
        new("Stardew Valley", "План первой весны", 120m, "Календарь посадок на 28 дней с расчётом затрат на семена."),
        new("Dota 2", "Разбор линии поддержки", 350m, "Разберём первые десять минут одного вашего матча по записи и отметим три решения для следующей игры."),
        new("Terraria", "Арена для первых боссов", 149m, "Схема арены до хардмода с размерами платформ и перечнем материалов."),
        new("Rocket League", "Тренировка ударов с отскока", 210m, "План из пяти упражнений для попадания в створ после отскока мяча."),
        new("Factorio", "Железная дорога с двумя станциями", 450m, "Чертёж однопутной линии с разъездом и пояснениями к сигналам."),
        new("Minecraft", "Маяк для приморской базы", 240m, "Послойная схема башни высотой 24 блока с двумя вариантами палитры."),
        new("Stardew Valley", "Расстановка бочек в сарае", 190m, "План большого сарая с проходами и удобным маршрутом сбора."),
        new("Dota 2", "Тренировка добиваний", 170m, "Три упражнения в лобби. После занятия сравним число добитых крипов за пять минут."),
        new("Terraria", "Подготовка к хардмоду", 250m, "Список снаряжения и порядок подготовки базы с учётом вашего класса."),
        new("Rocket League", "Разбор одного матча 2×2", 400m, "По записи игры отметим моменты для смены позиции и возвращения в защиту."),
        new("Factorio", "Блок плавки железа", 180m, "Чертёж линии для каменных печей с подачей угля и руды по ленте."),
        new("Minecraft", "Портовый квартал", 1500m, "План на четыре постройки с набережной, складом и двумя причалами."),
        new("Stardew Valley", "Маршрут по шахте", 99m, "Памятка для первых сорока этажей с выбором еды и инструментов."),
        new("Dota 2", "Разбор командной игры", 1250m, "Разбор одной записи всей пятёркой. На выходе — список моментов с таймкодами."),
        new("Terraria", "Домики для лесного пилона", 175m, "Два варианта небольшого поселения с указанием размеров комнат."),
        new("Rocket League", "Основы игры вратарём", 299.5m, "Получасовая тренировка отражения ударов и выбора позиции у ворот."),
        new("Factorio", "Наука для стартовой базы", 320m, "Схема производства красных и зелёных научных пакетов и список компонентов."),
        new("Minecraft", "Оранжерея под стеклом", 280m, "Планировка теплицы 15×11 с дорожками, освещением и местом под воду."),
        new("Stardew Valley", "План фруктового сада", 225m, "Схема посадок с расстояниями для саженцев и дорожками для сбора урожая."),
        new("Dota 2", "Маршрут обзора для поддержки", 199m, "По карте одной игры разберём места для наблюдателей и безопасные подходы."),
        new("Terraria", "Хранилище для мастерской", 130m, "Схема размещения сундуков и станций крафта для базы двух игроков."),
        new("Rocket League", "Маршруты малого ускорения", 150m, "Четыре упражнения для сбора малых зарядов без потери позиции."),
        new("Factorio", "Автоматика нефтепереработки", 1150m, "Схема управления насосами по уровню запасов и инструкция по подключению."),
        new("Minecraft", "Горный мост", 380m, "Схема моста через ущелье на 32 блока с двумя вариантами опор.", LotStatus.Pending),
        new("Stardew Valley", "Летняя ферма без спринклеров", 155m, "План компактных грядок и утренний маршрут полива на первое лето.", LotStatus.Pending),
        new("Dota 2", "Подготовка к матчу на миде", 300m, "Тренировка стартового закупа и первых трёх волн в лобби.", LotStatus.Pending),
        new("Terraria", "Сборка для призывателя", 450m, "Список экипировки и маршрут получения предметов до механических боссов.", LotStatus.Pending),
        new("Rocket League", "Первый воздушный удар", 325m, "Упражнения на взлёт, поворот корпуса и касание мяча в воздухе.", LotStatus.Pending),
        new("Factorio", "Разгрузочная станция", 590m, "Чертёж четырёхвагонной станции с буферными сундуками и балансировкой лент.", LotStatus.Pending),
        new("Minecraft", "Постройка на заказ", 900m, "Подготовлю проект постройки для вашей базы.", LotStatus.Rejected, "Уточните размеры постройки и формат результата."),
        new("Terraria", "Помощь с прохождением", 500m, "Помогу пройти сложный этап игры.", LotStatus.Rejected, "Укажите этап прохождения и продолжительность сессии."),
    ];

    public static async Task<int> ImportAsync(ApplicationDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Serialize imports, including imports started on different development machines.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(81734, 1)");

        var sellerId = await db.AppUsers
            .Where(u => u.NormalizedEmail == "SELLER@TEST.COM" && !u.IsBlocked
                && (u.Roles & SiteRole.Seller) == SiteRole.Seller)
            .Select(u => u.Id).SingleOrDefaultAsync();
        if (sellerId is null)
            throw new InvalidOperationException("Для загрузки нужен активный тестовый продавец seller@test.com с ролью Seller.");

        var titles = (await db.Lots.Where(l => l.SellerId == sellerId)
            .Select(l => l.Title).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        var added = 0;
        var now = DateTime.UtcNow;
        foreach (var offer in Offers)
        {
            var title = $"{offer.Game} · {offer.Title}";
            if (!titles.Add(title))
                continue;
            db.Lots.Add(new Lot
            {
                SellerId = sellerId, Title = title, Price = offer.Price, Status = offer.Status,
                Description = offer.Description + " Учебный лот TradeLiga.",
                RejectionReason = offer.RejectionReason, CreatedAtUtc = now.AddMinutes(-added)
            });
            added++;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return added;
    }
}
