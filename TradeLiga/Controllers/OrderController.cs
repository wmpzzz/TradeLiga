using Npgsql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly ApplicationDbContext _db;
    public OrdersController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Buyer,Administrator")]
    public async Task<IActionResult> Create(int lotId, Guid purchaseToken, long quotedKopecks)
    {
        if (purchaseToken == Guid.Empty)
            return BadRequest("Откройте карточку лота и повторите покупку.");

        var lot = await _db.Lots.FindAsync(lotId);

        if (lot is null || lot.Status != LotStatus.Approved)
            return NotFound();

        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        if (lot.SellerId == buyerId)
            return BadRequest("Нельзя купить собственный лот.");

        if (lot.Price <= 0 || lot.Price * 100 != quotedKopecks)
        {
            TempData["PaymentError"] = "Цена изменилась. Проверьте её перед покупкой.";
            return RedirectToAction("Details", "Lots", new { id = lot.Id });
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var order = new Order
        {
            LotId = lot.Id,
            BuyerId = buyerId,
            PurchaseToken = purchaseToken,
            PaidAmount = lot.Price,
            Status = OrderStatus.New
        };

        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Orders_BuyerId_PurchaseToken" })
        {
            await transaction.RollbackAsync();
            return RedirectToAction(nameof(My));
        }

        var debited = await _db.AppUsers.Where(u => u.Id == buyerId && u.DemoBalance >= lot.Price)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.DemoBalance, u => u.DemoBalance - lot.Price));
        if (debited == 0)
        {
            await transaction.RollbackAsync();
            TempData["PaymentError"] = "Недостаточно демо-средств для покупки.";
            return RedirectToAction("Details", "Lots", new { id = lot.Id });
        }

        await transaction.CommitAsync();

        return RedirectToAction(nameof(My));
    }

    [HttpGet]
    [Authorize(Roles = "Buyer,Administrator")]
    public async Task<IActionResult> My()
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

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
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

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
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var query = _db.Orders
            .Where(order => order.Id == id &&
                            order.Status == OrderStatus.New);

        if (!User.IsInRole("Administrator"))
            query = query.Where(order => order.Lot.SellerId == sellerId);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var payment = await query.Select(o => new { o.PaidAmount, o.Lot.SellerId }).SingleOrDefaultAsync();
        if (payment is null)
            return RedirectToAction(nameof(Sales));

        var changed = await query.ExecuteUpdateAsync(setters =>
            setters.SetProperty(order => order.Status, OrderStatus.Completed));

        if (changed == 0)
            return RedirectToAction(nameof(Sales));

        if (payment.PaidAmount is decimal amount)
        {
            var credited = await _db.AppUsers.Where(u => u.Id == payment.SellerId)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.DemoBalance, u => u.DemoBalance + amount));
            if (credited == 0)
                return Conflict("Не удалось найти счёт продавца. Заказ остался открытым.");
        }
        await transaction.CommitAsync();

        return RedirectToAction(nameof(Sales));
    }
}
