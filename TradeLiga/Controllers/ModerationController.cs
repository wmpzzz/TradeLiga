using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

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
    public async Task<IActionResult> Index()
    {
        var lots = await _db.Lots
            .Where(lot => lot.Status == LotStatus.Pending)
            .OrderBy(lot => lot.CreatedAtUtc)
            .ToListAsync();

        return View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, uint version)
    {
        var changed = await _db.Lots
            .Where(lot => lot.Id == id && lot.Status == LotStatus.Pending && lot.Version == version)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(lot => lot.Status, LotStatus.Approved)
                .SetProperty(lot => lot.RejectionReason, (string?)null));

        if (changed == 0)
            TempData["Error"] = "Лот изменился. Проверьте его актуальное состояние.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string reason, uint version)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            TempData["Error"] = "Укажите причину отклонения до 500 символов.";
            return RedirectToAction(nameof(Index));
        }

        var changed = await _db.Lots
            .Where(lot => lot.Id == id && lot.Status == LotStatus.Pending && lot.Version == version)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(lot => lot.Status, LotStatus.Rejected)
                .SetProperty(lot => lot.RejectionReason, reason.Trim()));

        if (changed == 0)
            TempData["Error"] = "Лот изменился. Проверьте его актуальное состояние.";

        return RedirectToAction(nameof(Index));
    }
}