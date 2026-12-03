using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

public class SellersController(ApplicationDbContext db) : Controller
{
    private IQueryable<AppUser> PublicSellers(string id) => db.AppUsers.Where(u => u.Id == id &&
        ((u.Roles & (SiteRole.Seller | SiteRole.Administrator)) != 0 || db.Lots.Any(l => l.SellerId == u.Id)));

    [HttpGet]
    public async Task<IActionResult> Photo(string id)
    {
        var picture = await (from seller in PublicSellers(id)
            join photo in db.ProfilePhotos on seller.Id equals photo.UserId
            select photo.Picture).SingleOrDefaultAsync();
        return picture is null ? NotFound() : File(picture, "image/jpeg");
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id, int page = 1, int reviewPage = 1)
    {
        var seller = await PublicSellers(id).Select(u => new
        {
            u.Nickname, u.CreatedAtUtc, HasPhoto = db.ProfilePhotos.Any(p => p.UserId == u.Id),
            Sales = db.Orders.Count(o => o.Lot.SellerId == u.Id && o.Status == OrderStatus.Completed)
        }).SingleOrDefaultAsync();
        if (seller is null) return NotFound();

        var query = db.AvailableLots.AsNoTracking().Where(l => l.SellerId == id);
        const int pageSize = 20;
        var count = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        var lots = await query.OrderByDescending(l => l.CreatedAtUtc).ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new SellerProfile(id, seller.Nickname, seller.CreatedAtUtc, seller.HasPhoto,
            seller.Sales, lots, count, page, pages, reviewPage));
    }
}
