using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TradeLiga.Data;
using TradeLiga.Models;
using TradeLiga.Services;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Controllers;

public class LotsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly GameCatalog _catalog;
    public LotsController(ApplicationDbContext db, GameCatalog catalog)
    {
        _db = db;
        _catalog = catalog;
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Create() => await Editor();

    private async Task<ViewResult> Editor(Lot? lot = null)
    {
        ViewData["Games"] = await _catalog.ListAsync();
        return View("Create", lot);
    }

    private async Task<string> ComposeTitle(string? title, string? game)
    {
        title = title?.Trim() ?? "";
        game = game?.Trim();
        if (string.IsNullOrEmpty(game))
        {
            if (title.Contains(" · ")) ModelState.AddModelError("game", "Введите название категории в поле «Игра или сервис».");
            return title;
        }
        if (game.Length > 96 || game.Contains('·') || game.Any(char.IsControl))
        {
            ModelState.AddModelError("game", "Введите до 96 символов без переносов строк и знака «·».");
            return title;
        }
        var selected = await _catalog.FindAsync(game);
        return title.Length == 0 ? "" : $"{selected?.Name ?? game} · {title}";
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Mine(LotStatus? status)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var lots = _db.Lots.AsNoTracking().Where(l => l.SellerId == userId);
        if (status.HasValue && Enum.IsDefined(status.Value))
        {
            lots = lots.Where(l => l.Status == status);
            ViewData["Status"] = status.Value;
        }
        return View(await lots.OrderByDescending(l => l.CreatedAtUtc).ThenByDescending(l => l.Id).ToListAsync());
    }

    private IQueryable<Lot> EditableLots(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _db.Lots.Where(l => l.Id == id && l.SellerId == userId &&
            (l.Status == LotStatus.Rejected || l.Status == LotStatus.Pending));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller,Administrator")]
    public Task<IActionResult> Withdraw(int id, uint version) =>
        ChangeAvailability(id, version, LotStatus.Approved, LotStatus.Withdrawn);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller,Administrator")]
    public Task<IActionResult> Resubmit(int id, uint version) =>
        ChangeAvailability(id, version, LotStatus.Withdrawn, LotStatus.Pending);

    private async Task<IActionResult> ChangeAvailability(int id, uint version, LotStatus from, LotStatus to)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var changed = await _db.Lots.Where(l => l.Id == id && l.SellerId == sellerId &&
            l.Status == from && l.Version == version)
            .ExecuteUpdateAsync(update => update.SetProperty(l => l.Status, to));
        if (changed == 0) TempData["PhotoError"] = "Состояние лота изменилось. Обновите карточку.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Revise(int id)
    {
        var lot = await EditableLots(id).AsNoTracking().SingleOrDefaultAsync();
        if (lot is null) return NotFound();
        ViewData["Copy"] = await _db.Orders.AnyAsync(o => o.LotId == id);
        return await Editor(lot);
    }

    [HttpPost]
    [Authorize(Roles = "Seller,Administrator")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(LotPhotoReader.RequestLimit)]
    public async Task<IActionResult> Revise(int id, uint version, string title, string description, decimal price,
        List<IFormFile> photos, bool removePhotos, string? game)
    {
        var query = EditableLots(id).Where(l => l.Version == version && !_db.Orders.Any(o => o.LotId == l.Id));
        var lot = await query.AsNoTracking().SingleOrDefaultAsync();
        if (lot is null)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!await _db.Lots.AnyAsync(l => l.Id == id && l.SellerId == userId)) return NotFound();
            TempData["PhotoError"] = "Лот уже изменился. Откройте актуальную версию перед редактированием.";
            return RedirectToAction(nameof(Details), new { id });
        }
        title = await ComposeTitle(title, game);
        if (!ModelState.IsValid || !ValidLot(title, description, price))
        {
            ModelState.AddModelError("", "Проверьте цену и описание. Игра и название вместе с разделителем должны занимать до 100 символов. В названии игры нельзя использовать «·».");
            return await Editor(lot);
        }
        List<LotPhoto>? replacements = null;
        if (photos.Count > 0 && removePhotos)
        {
            ModelState.AddModelError("photos", "Выберите новые фотографии или удалите текущие.");
            return await Editor(lot);
        }
        try
        {
            if (photos.Count > 0 || removePhotos) replacements = LotPhotoReader.Read(photos, 0);
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError("photos", ex.Message);
            return await Editor(lot);
        }
        var photoCount = replacements?.Count ?? lot.PhotoCount;
        await using var tx = await _db.Database.BeginTransactionAsync();
        var changed = await query.ExecuteUpdateAsync(update => update
            .SetProperty(l => l.PhotoCount, photoCount)
            .SetProperty(l => l.Title, title.Trim())
            .SetProperty(l => l.Description, description.Trim())
            .SetProperty(l => l.Price, price)
            .SetProperty(l => l.Status, LotStatus.Pending)
            .SetProperty(l => l.RejectionReason, (string?)null));
        if (changed == 0)
        {
            TempData["PhotoError"] = "Лот уже изменился. Проверьте его состояние.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (replacements is not null)
        {
            await _db.LotPhotos.Where(p => p.LotId == id).ExecuteDeleteAsync();
            foreach (var photo in replacements) photo.LotId = id;
            _db.LotPhotos.AddRange(replacements);
            await _db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool ValidLot(string? title, string? description, decimal price) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 100 && !title.Contains((char)0) &&
        !string.IsNullOrWhiteSpace(description) && description.Length <= 2000 && !description.Contains((char)0) &&
        price is >= 0.01m and <= 1000000m && decimal.Round(price, 2) == price;

    private IOrderedQueryable<Lot> SearchLots(string? term, string? game, decimal? minPrice, decimal? maxPrice, string? sort)
    {
        var query = _db.AvailableLots.AsNoTracking();
        if (!string.IsNullOrEmpty(game))
        {
            var prefix = game.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + " · %";
            query = query.Where(l => EF.Functions.ILike(l.Title, prefix, "!"));
        }
        if (!string.IsNullOrEmpty(term))
        {
            var escaped = term.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
            var pattern = $"%{escaped}%";
            query = query.Where(lot => EF.Functions.ILike(lot.Title, pattern, "!") ||
                EF.Functions.ILike(lot.Description, pattern, "!"));
        }
        if (minPrice.HasValue) query = query.Where(l => l.Price >= minPrice.Value);
        if (maxPrice.HasValue) query = query.Where(l => l.Price <= maxPrice.Value);

        var ordered = sort switch
        {
            "cheaper" => query.OrderBy(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            "pricier" => query.OrderByDescending(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            _ => query.OrderByDescending(l => l.CreatedAtUtc)
        };
        return ordered.ThenByDescending(l => l.Id);
    }

    [HttpGet]
    public async Task<IActionResult> Suggestions(string? q, string? game, decimal? minPrice, decimal? maxPrice, string? sort, CancellationToken cancellationToken)
    {
        var term = q?.Replace("\0", "").Trim();
        if (string.IsNullOrEmpty(term) || term.Length > 200) return NoContent();
        if (cancellationToken.IsCancellationRequested) return NoContent();

        try
        {
            var games = await _catalog.GetAsync(cancellationToken);
            var categories = games.Values.Where(g => g.Name.Replace('-', ' ').Contains(term.Replace('-', ' '), StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(g => g.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase))
                .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).Take(4).ToList();
            var lots = await SearchLots(term, game, minPrice, maxPrice, sort)
                .Select(l => new { l.Id, l.Title, l.Price, l.PhotoCount }).Take(5).ToListAsync(cancellationToken);
            var products = lots.Select(l =>
            {
                var parts = l.Title.Split(" · ", 2, StringSplitOptions.TrimEntries);
                var category = parts.Length == 2 ? games.GetValueOrDefault(parts[0]) : null;
                var image = l.PhotoCount > 0
                    ? Url.Action(nameof(Photo), new { id = l.Id, position = 1, thumbnail = true })
                    : category?.ImageUrl(Url);
                return new SearchProduct(l.Id, parts[^1], category?.Name, l.Price, image);
            }).ToList();
            return PartialView("_SearchSuggestions", new SearchSuggestions(categories, products));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return NoContent();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? game, string? sort, decimal? minPrice, decimal? maxPrice, int page = 1, bool fragment = false)
    {
        if (!fragment) ViewData["Games"] = await _catalog.ListAsync();
        ViewData["Game"] = game;
        var term = q?.Replace("\0", "").Trim();
        ViewData["Search"] = term;
        IQueryable<Lot> ordered = SearchLots(term, game, minPrice, maxPrice, sort);
        ViewData["MinPrice"] = minPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ViewData["MaxPrice"] = maxPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!ModelState.IsValid || minPrice < 0 || maxPrice < 0 || minPrice > maxPrice)
        {
            ViewData["FilterError"] = "Укажите корректные границы цены: минимум не должен превышать максимум.";
            ordered = ordered.Where(l => false);
        }
        ViewData["Sort"] = sort is "cheaper" or "pricier" ? sort : null;
        const int pageSize = 20;
        var count = await ordered.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Max(1, page);
        if (!fragment) page = Math.Min(page, pages);
        ViewData["Count"] = count;
        ViewData["Page"] = page;
        ViewData["Pages"] = pages;
        List<Lot> lots = page > pages ? [] : await ordered
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return fragment ? PartialView("_CatalogBatch", lots) : View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    [RequestSizeLimit(LotPhotoReader.RequestLimit)]
    public async Task<IActionResult> Create(
        string title, string description, decimal price, List<IFormFile> photos, string? game)
    {
        title = await ComposeTitle(title, game);
        if (!ModelState.IsValid || !ValidLot(title, description, price))
        {
            ModelState.AddModelError(
                string.Empty, "Проверьте цену и описание. Игра и название вместе с разделителем должны занимать до 100 символов. В названии игры нельзя использовать «·».");
            return await Editor();
        }

        var lot = new Lot
        {
            Title = title.Trim(),
            Description = description.Trim(),
            Price = price,
            SellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Status = LotStatus.Pending
        };

        try
        {
            lot.Photos = LotPhotoReader.Read(photos, 0);
            lot.PhotoCount = lot.Photos.Count;
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError("photos", ex.Message);
            return await Editor();
        }
        _db.Lots.Add(lot);
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Details), new { id = lot.Id });
    }

    [HttpPost]
    [Authorize(Roles = "Seller,Administrator")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(LotPhotoReader.RequestLimit)]
    public async Task<IActionResult> AddPhotos(int id, List<IFormFile> photos)
    {
        var owned = _db.Lots.Where(l => l.Id == id);
        if (!User.IsInRole(nameof(SiteRole.Administrator)))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            owned = owned.Where(l => l.SellerId == userId);
        }
        owned = owned.Where(l => l.Status != LotStatus.Withdrawn);
        var count = await owned.Select(l => (int?)l.PhotoCount).SingleOrDefaultAsync();
        if (count is null) return NotFound();
        try
        {
            if (photos.Count == 0) throw new InvalidDataException("Выберите изображения.");
            var additions = LotPhotoReader.Read(photos, count.Value);
            await using var tx = await _db.Database.BeginTransactionAsync();
            var changed = await owned.Where(l => l.PhotoCount == count.Value)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.PhotoCount, count.Value + additions.Count)
                    .SetProperty(l => l.Status, LotStatus.Pending).SetProperty(l => l.RejectionReason, (string?)null));
            if (changed == 0)
                throw new InvalidDataException("Лот уже изменился. Проверьте изображения и повторите загрузку.");
            foreach (var photo in additions) photo.LotId = id;
            _db.LotPhotos.AddRange(additions);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (InvalidDataException ex) { TempData["PhotoError"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    private IQueryable<Lot> VisibleLots()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (User.IsInRole(nameof(SiteRole.Moderator)) || User.IsInRole(nameof(SiteRole.Administrator)))
            return _db.Lots;
        return _db.Lots.Where(l => l.Status == LotStatus.Approved || l.SellerId == id ||
            (l.Status == LotStatus.Withdrawn && _db.Orders.Any(o => o.LotId == l.Id && o.BuyerId == id)));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Photo(int id, int position, bool thumbnail = false)
    {
        var photos = VisibleLots().Where(l => l.Id == id).SelectMany(l => l.Photos).Where(p => p.Position == position);
        var bytes = await photos.Select(p => thumbnail ? p.Thumbnail : p.Picture).SingleOrDefaultAsync();
        return bytes is null ? NotFound() : File(bytes, "image/jpeg");
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var lot = await VisibleLots().SingleOrDefaultAsync(l => l.Id == id);
        if (lot is null) return NotFound();
        var separator = lot.Title.IndexOf(" · ", StringComparison.Ordinal);
        var prefix = separator > 0 ? lot.Title[..(separator + 3)] : null;
        var approved = _db.AvailableLots.AsNoTracking();
        var related = approved.Where(l => l.Id != id && (l.SellerId == lot.SellerId ||
            (prefix != null && l.Title.StartsWith(prefix))));
        ViewData["RelatedLots"] = await related
            .OrderByDescending(l => prefix != null && l.Title.StartsWith(prefix))
            .ThenByDescending(l => l.CreatedAtUtc).ThenByDescending(l => l.Id)
            .Take(5).ToListAsync();
        ViewData["SellerName"] = await _db.AppUsers.Where(u => u.Id == lot.SellerId).Select(u => u.Nickname).SingleOrDefaultAsync() ?? "Продавец";
        ViewData["CanOrder"] = lot.Status == LotStatus.Approved && await _db.ActiveSellers.AnyAsync(u => u.Id == lot.SellerId);
        ViewData["SellerLots"] = await approved.CountAsync(l => l.SellerId == lot.SellerId);
        return View(lot);
    }
}
