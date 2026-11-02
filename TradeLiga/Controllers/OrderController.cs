using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public OrdersController(
        ApplicationDbContext db,
        UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Buyer,Administrator")]
    public async Task<IActionResult> Create(int lotId)
    {
        var lot = await _db.Lots.FindAsync(lotId);

        if (lot is null || lot.Status != LotStatus.Approved)
            return NotFound();

        var buyerId = _userManager.GetUserId(User)!;

        if (lot.SellerId == buyerId)
            return BadRequest("Нельзя купить собственный лот.");

        var order = new Order
        {
            LotId = lot.Id,
            BuyerId = buyerId,
            Status = OrderStatus.New
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(My));
    }

    [HttpGet]
    [Authorize(Roles = "Buyer,Administrator")]
    public async Task<IActionResult> My()
    {
        var buyerId = _userManager.GetUserId(User)!;

        var orders = await _db.Orders
            .Include(order => order.Lot)
            .Where(order => order.BuyerId == buyerId)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToListAsync();

        return View(orders);
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Sales()
    {
        var sellerId = _userManager.GetUserId(User)!;

        var query = _db.Orders
            .Include(order => order.Lot)
            .AsQueryable();

        if (!User.IsInRole("Administrator"))
            query = query.Where(order => order.Lot.SellerId == sellerId);

        var orders = await query
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToListAsync();

        return View(orders);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Complete(int id)
    {
        var sellerId = _userManager.GetUserId(User)!;

        var query = _db.Orders
            .Where(order => order.Id == id &&
                            order.Status == OrderStatus.New);

        if (!User.IsInRole("Administrator"))
            query = query.Where(order => order.Lot.SellerId == sellerId);

        var changed = await query.ExecuteUpdateAsync(setters =>
            setters.SetProperty(order => order.Status, OrderStatus.Completed));

        if (changed == 0)
            return NotFound();

        return RedirectToAction(nameof(Sales));
    }
}
