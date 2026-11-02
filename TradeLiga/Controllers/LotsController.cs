using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TradeLiga.Data;
using TradeLiga.Models;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Controllers;

public class LotsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public LotsController(
        ApplicationDbContext db,
        UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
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
            SellerId = _userManager.GetUserId(User)!,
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
        var userId = _userManager.GetUserId(User);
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