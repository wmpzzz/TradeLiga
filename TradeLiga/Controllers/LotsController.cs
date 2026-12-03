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
    public LotsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Create() => await Editor();

    private IQueryable<string> GameNames() => _db.AvailableLots.Where(l => l.Title.IndexOf(" · ") > 0)
        .Select(l => l.Title.Substring(0, l.Title.IndexOf(" · "))).Distinct().OrderBy(name => name);

    private async Task<ViewResult> Editor(Lot? lot = null)
    {
        ViewData["Games"] = await GameNames().ToListAsync();
        return View("Create", lot);
    }

    private static string ComposeTitle(string? title, string? game) =>
        string.IsNullOrWhiteSpace(game) || string.IsNullOrWhiteSpace(title)
            ? title?.Trim() ?? ""
            : $"{game.Trim()} · {title.Trim()}";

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

    private IQueryable<Lot> RejectedLots(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _db.Lots.Where(l => l.Id == id && l.SellerId == userId && l.Status == LotStatus.Rejected);
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Revise(int id)
    {
        var lot = await RejectedLots(id).AsNoTracking().SingleOrDefaultAsync();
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
        var query = RejectedLots(id).Where(l => l.Version == version && !_db.Orders.Any(o => o.LotId == l.Id));
        var lot = await query.AsNoTracking().SingleOrDefaultAsync();
        if (lot is null) return NotFound();
        title = ComposeTitle(title, game);
        if (!ValidLot(title, description, price) || game?.Contains('·') == true)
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

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? game, string? sort, decimal? minPrice, decimal? maxPrice, int page = 1)
    {
        var query = _db.AvailableLots.AsNoTracking();
        ViewData["Games"] = await GameNames().ToListAsync();
        ViewData["Game"] = game;
        if (!string.IsNullOrEmpty(game))
            query = query.Where(l => l.Title.StartsWith(game + " · "));
        var term = q?.Replace("\0", "").Trim();
        ViewData["Search"] = term;
        if (!string.IsNullOrEmpty(term))
        {
            var escaped = term.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
            var pattern = $"%{escaped}%";
            query = query.Where(lot => EF.Functions.ILike(lot.Title, pattern, "!") ||
                EF.Functions.ILike(lot.Description, pattern, "!"));
        }
        ViewData["MinPrice"] = minPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ViewData["MaxPrice"] = maxPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!ModelState.IsValid || minPrice < 0 || maxPrice < 0 || minPrice > maxPrice)
        {
            ViewData["FilterError"] = "Укажите корректные границы цены: минимум не должен превышать максимум.";
            query = query.Where(l => false);
        }
        if (minPrice.HasValue) query = query.Where(l => l.Price >= minPrice.Value);
        if (maxPrice.HasValue) query = query.Where(l => l.Price <= maxPrice.Value);

        ViewData["Sort"] = sort is "cheaper" or "pricier" ? sort : null;
        var ordered = sort switch
        {
            "cheaper" => query.OrderBy(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            "pricier" => query.OrderByDescending(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            _ => query.OrderByDescending(l => l.CreatedAtUtc)
        };
        const int pageSize = 20;
        var count = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        ViewData["Count"] = count;
        ViewData["Page"] = page;
        ViewData["Pages"] = pages;
        var lots = await ordered.ThenByDescending(l => l.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    [RequestSizeLimit(LotPhotoReader.RequestLimit)]
    public async Task<IActionResult> Create(
        string title, string description, decimal price, List<IFormFile> photos, string? game)
    {
        title = ComposeTitle(title, game);
        if (!ValidLot(title, description, price) || game?.Contains('·') == true)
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
        return _db.Lots.Where(l => l.Status == LotStatus.Approved || l.SellerId == id);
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
