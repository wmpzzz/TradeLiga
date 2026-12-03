using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

public class SellersController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var nickname = await db.AppUsers.Where(u => u.Id == id &&
            ((u.Roles & (SiteRole.Seller | SiteRole.Administrator)) != 0 || db.Lots.Any(l => l.SellerId == id))).Select(u => u.Nickname).SingleOrDefaultAsync();
        if (nickname is null) return NotFound();

        var lots = await db.Lots.AsNoTracking().Where(l => l.SellerId == id && l.Status == LotStatus.Approved)
            .OrderByDescending(l => l.CreatedAtUtc).ToListAsync();
        ViewData["Title"] = nickname;
        ViewData["SellerId"] = id;
        return View(lots);
    }
}
