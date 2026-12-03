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
    public IActionResult Create()
    {
        return View();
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
        return View("Create", lot);
    }

    [HttpPost]
    [Authorize(Roles = "Seller,Administrator")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revise(int id, uint version, string title, string description, decimal price)
    {
        var query = RejectedLots(id).Where(l => l.Version == version && !_db.Orders.Any(o => o.LotId == l.Id));
        var lot = await query.AsNoTracking().SingleOrDefaultAsync();
        if (lot is null) return NotFound();
        if (!ValidLot(title, description, price))
        {
            ModelState.AddModelError("", "Проверьте название, описание и цену.");
            return View("Create", lot);
        }
        var changed = await query.ExecuteUpdateAsync(update => update
            .SetProperty(l => l.Title, title.Trim())
            .SetProperty(l => l.Description, description.Trim())
            .SetProperty(l => l.Price, price)
            .SetProperty(l => l.Status, LotStatus.Pending)
            .SetProperty(l => l.RejectionReason, (string?)null));
        if (changed == 0)
            TempData["PhotoError"] = "Лот уже изменился. Проверьте его состояние.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool ValidLot(string? title, string? description, decimal price) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 100 && !title.Contains((char)0) &&
        !string.IsNullOrWhiteSpace(description) && description.Length <= 2000 && !description.Contains((char)0) &&
        price is >= 0.01m and <= 1000000m && decimal.Round(price, 2) == price;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? game, string? sort)
    {
        var query = _db.Lots.AsNoTracking()
            .Where(lot => lot.Status == LotStatus.Approved);
        var games = await query.Where(l => l.Title.IndexOf(" · ") > 0)
            .Select(l => l.Title.Substring(0, l.Title.IndexOf(" · ")))
            .Distinct().OrderBy(name => name).ToListAsync();
        ViewData["Games"] = games;
        ViewData["Game"] = game;
        if (!string.IsNullOrEmpty(game))
            query = query.Where(l => l.Title.StartsWith(game + " · "));
        var term = q?.Trim();
        ViewData["Search"] = term;
        if (!string.IsNullOrEmpty(term))
        {
            var escaped = term.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
            var pattern = $"%{escaped}%";
            query = query.Where(lot => EF.Functions.ILike(lot.Title, pattern, "!") ||
                EF.Functions.ILike(lot.Description, pattern, "!"));
        }
        ViewData["Sort"] = sort is "cheaper" or "pricier" ? sort : null;
        var ordered = sort switch
        {
            "cheaper" => query.OrderBy(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            "pricier" => query.OrderByDescending(l => l.Price).ThenByDescending(l => l.CreatedAtUtc),
            _ => query.OrderByDescending(l => l.CreatedAtUtc)
        };
        var lots = await ordered.ThenByDescending(l => l.Id)
            .ToListAsync();

        return View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    [RequestSizeLimit(LotPhotoReader.RequestLimit)]
    public async Task<IActionResult> Create(
        string title, string description, decimal price, List<IFormFile> photos)
    {
        if (!ValidLot(title, description, price))
        {
            ModelState.AddModelError(
                string.Empty, "Заполните все поля и укажите цену больше нуля.");
            return View();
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
            return View();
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
        var approved = _db.Lots.AsNoTracking().Where(l => l.Status == LotStatus.Approved);
        var related = approved.Where(l => l.Id != id && (l.SellerId == lot.SellerId ||
            (prefix != null && l.Title.StartsWith(prefix))));
        ViewData["RelatedLots"] = await related
            .OrderByDescending(l => prefix != null && l.Title.StartsWith(prefix))
            .ThenByDescending(l => l.CreatedAtUtc).ThenByDescending(l => l.Id)
            .Take(5).ToListAsync();
        ViewData["SellerName"] = await _db.AppUsers.Where(u => u.Id == lot.SellerId).Select(u => u.Nickname).SingleOrDefaultAsync() ?? "Продавец";
        ViewData["SellerLots"] = await approved.CountAsync(l => l.SellerId == lot.SellerId);
        return View(lot);
    }
}
