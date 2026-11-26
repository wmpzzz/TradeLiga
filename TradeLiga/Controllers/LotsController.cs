using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TradeLiga.Data;
using TradeLiga.Models;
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
    public async Task<IActionResult> Index()
    {
        var lots = await _db.Lots
            .Where(lot => lot.Status == LotStatus.Approved)
            .OrderByDescending(lot => lot.CreatedAtUtc)
            .ToListAsync();

        return View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Create(
        string title, string description, decimal price)
    {
        if (string.IsNullOrWhiteSpace(title) ||
            string.IsNullOrWhiteSpace(description) ||
            price <= 0)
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

        _db.Lots.Add(lot);
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Details), new { id = lot.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var lot = await _db.Lots.FindAsync(id);
        if (lot is null)
            return NotFound();

        // Лот на проверке виден только автору и администрации.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (lot.Status != LotStatus.Approved &&
            lot.SellerId != userId &&
            !User.IsInRole("Moderator") &&
            !User.IsInRole("Administrator"))
        {
            return NotFound();
        }

        return View(lot);
    }
}
