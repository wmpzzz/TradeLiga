using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;
using TradeLiga.Services;

namespace TradeLiga.Controllers;

[Authorize(Roles = "Moderator,Administrator")]
public class ModerationController : Controller
{
    private readonly ApplicationDbContext _db;

    public ModerationController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(LotStatus status = LotStatus.Pending, string? sellerId = null, int page = 1)
    {
        const int pageSize = 20;
        if (!Enum.IsDefined(status)) status = LotStatus.Pending;
        var lots = _db.Lots.AsNoTracking().Where(lot => lot.Status == status);
        if (!string.IsNullOrEmpty(sellerId))
            lots = lots.Where(lot => lot.SellerId == sellerId);

        var total = await lots.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        var ordered = status == LotStatus.Pending
            ? lots.OrderBy(lot => lot.CreatedAtUtc).ThenBy(lot => lot.Id)
            : lots.OrderByDescending(lot => lot.CreatedAtUtc).ThenByDescending(lot => lot.Id);
        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(lot => new ModerationItem(lot, _db.AppUsers.Where(u => u.Id == lot.SellerId)
                .Select(u => u.Nickname).FirstOrDefault())).ToListAsync();
        return View(new ModerationQueue(items, status, sellerId, page, pages));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, uint version, [FromServices] GameCatalog catalog, string? sellerId = null, int page = 1)
    {
        var pending = _db.Lots.Where(lot => lot.Id == id && lot.Status == LotStatus.Pending && lot.Version == version);
        var title = await pending.Select(l => l.Title).SingleOrDefaultAsync();
        if (title != null && await catalog.ProposedCategoryAsync(title) != null)
        {
            TempData["Error"] = "Сначала подтвердите категорию и добавьте её обложку.";
            return RedirectToAction(nameof(Index), new { sellerId, page });
        }
        var changed = await pending.ExecuteUpdateAsync(setters => setters
                .SetProperty(lot => lot.Status, LotStatus.Approved)
                .SetProperty(lot => lot.RejectionReason, (string?)null));

        if (changed == 0)
            TempData["Error"] = "Лот изменился. Проверьте его актуальное состояние.";

        return RedirectToAction(nameof(Index), new { sellerId, page });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string reason, uint version, string? sellerId = null, int page = 1)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            TempData["Error"] = "Укажите причину отклонения до 500 символов.";
            return RedirectToAction(nameof(Index), new { sellerId, page });
        }

        var changed = await _db.Lots
            .Where(lot => lot.Id == id && lot.Status == LotStatus.Pending && lot.Version == version)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(lot => lot.Status, LotStatus.Rejected)
                .SetProperty(lot => lot.RejectionReason, reason.Trim()));

        if (changed == 0)
            TempData["Error"] = "Лот изменился. Проверьте его актуальное состояние.";

        return RedirectToAction(nameof(Index), new { sellerId, page });
    }
}
