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

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var lot = await _db.Lots.FromSqlInterpolated(
            $"""SELECT *, xmin FROM "Lots" WHERE "Id" = {lotId} FOR SHARE""")
            .AsNoTracking().SingleOrDefaultAsync();

        if (lot is null || lot.Status != LotStatus.Approved || !await _db.ActiveSellers.AnyAsync(u => u.Id == lot.SellerId))
            return NotFound();

        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        if (lot.SellerId == buyerId)
            return BadRequest("Нельзя купить собственный лот.");

        if (lot.Price <= 0 || lot.Price * 100 != quotedKopecks)
        {
            TempData["PaymentError"] = "Цена изменилась. Проверьте её перед покупкой.";
            return RedirectToAction("Details", "Lots", new { id = lot.Id });
        }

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
            var existingId = await _db.Orders.Where(o => o.BuyerId == buyerId && o.PurchaseToken == purchaseToken)
                .Select(o => o.Id).SingleAsync();
            return RedirectToAction("Index", "OrderChat", new { id = existingId });
        }

        var debited = await _db.AppUsers.Where(u => u.Id == buyerId && u.DemoBalance >= lot.Price)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.DemoBalance, u => u.DemoBalance - lot.Price));
        if (debited == 0)
        {
            await transaction.RollbackAsync();
            TempData["PaymentError"] = "На балансе недостаточно средств для покупки.";
            return RedirectToAction("Details", "Lots", new { id = lot.Id });
        }

        await transaction.CommitAsync();

        return RedirectToAction("Index", "OrderChat", new { id = order.Id });
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Details(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var orders = _db.Orders.AsNoTracking().Include(o => o.Lot).Include(o => o.Review).AsQueryable();
        if (!User.IsInRole(nameof(SiteRole.Administrator)))
            orders = orders.Where(o => o.BuyerId == userId || o.Lot.SellerId == userId);

        var order = await orders.SingleOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound();
        ViewData["SellerName"] = await _db.AppUsers.Where(u => u.Id == order.Lot.SellerId).Select(u => u.Nickname).SingleOrDefaultAsync() ?? "Продавец";
        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(int id, int rating, string? comment)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var order = await _db.Orders.Where(o => o.Id == id && o.BuyerId == userId)
            .Select(o => new { o.Status, o.Lot.SellerId }).SingleOrDefaultAsync();
        if (order is null) return NotFound();
        if (order.Status != OrderStatus.Completed || order.SellerId == userId) return Forbid();

        var body = comment?.Trim() ?? "";
        if (!ModelState.IsValid || rating < 1 || rating > 5 || body.Length > 1000 || body.Contains('\0'))
        {
            TempData["ReviewError"] = "Выберите оценку от 1 до 5 и укажите комментарий до 1000 символов.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.Reviews.Add(new Review { OrderId = id, Rating = rating, Comment = body });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_Reviews" })
        {
            TempData["ReviewError"] = "Отзыв об этой покупке уже опубликован.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public Task<IActionResult> My(OrderStatus? status, string? q, int page = 1)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return History(_db.Orders.Where(o => o.BuyerId == buyerId), status, q, page);
    }

    [HttpGet]
    [Authorize(Roles = "Seller,Administrator")]
    public Task<IActionResult> Sales(OrderStatus? status, string? q, int page = 1)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var orders = _db.Orders.AsQueryable();
        if (!User.IsInRole(nameof(SiteRole.Administrator)))
            orders = orders.Where(o => o.Lot.SellerId == sellerId);
        return History(orders, status, q, page);
    }

    private async Task<IActionResult> History(IQueryable<Order> orders, OrderStatus? status, string? q, int page)
    {
        const int pageSize = 20;
        if (status.HasValue && !Enum.IsDefined(status.Value))
            status = null;
        if (status.HasValue)
            orders = orders.Where(o => o.Status == status.Value);

        var term = q?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var number = term.TrimStart('№', '#').TrimStart();
            var hasNumber = int.TryParse(number, out var orderId) && orderId > 0;
            if (term.Length > 200 || term.Contains('\0'))
                orders = orders.Where(o => false);
            else
            {
                var escaped = term.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
                var pattern = $"%{escaped}%";
                orders = orders.Where(o => (hasNumber && o.Id == orderId) ||
                    EF.Functions.ILike(o.Lot.Title, pattern, "!"));
            }
        }
        var total = await orders.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        var items = await orders.AsNoTracking().Include(o => o.Lot).Include(o => o.Review)
            .OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new OrderHistory(items, status, term, page, pages));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Complete(int id)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var orders = _db.Orders.Where(o => o.Id == id && o.Status == OrderStatus.New);
        if (!User.IsInRole(nameof(SiteRole.Administrator)))
            orders = orders.Where(o => o.Lot.SellerId == sellerId);

        await orders.ExecuteUpdateAsync(update => update.SetProperty(o => o.Status, OrderStatus.Delivered));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(int id)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var query = _db.Orders.Where(o => o.Id == id && o.BuyerId == buyerId &&
            o.Status == OrderStatus.Delivered);
        return await Settle(id, query, OrderStatus.Completed);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller,Administrator")]
    public async Task<IActionResult> Refund(int id)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var query = _db.Orders.Where(o => o.Id == id &&
            (o.Status == OrderStatus.New || o.Status == OrderStatus.Delivered));
        if (!User.IsInRole(nameof(SiteRole.Administrator)))
            query = query.Where(o => o.Lot.SellerId == sellerId);
        return await Settle(id, query, OrderStatus.Cancelled);
    }

    private async Task<IActionResult> Settle(int id, IQueryable<Order> query, OrderStatus finalStatus)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var payment = await query.Select(o => new { o.PaidAmount, o.BuyerId, o.Lot.SellerId }).SingleOrDefaultAsync();
        if (payment is null)
            return RedirectToAction(nameof(Details), new { id });

        var changed = await query.ExecuteUpdateAsync(setters =>
            setters.SetProperty(order => order.Status, finalStatus));

        if (changed == 0)
            return RedirectToAction(nameof(Details), new { id });

        if (payment.PaidAmount is decimal amount)
        {
            var recipient = finalStatus == OrderStatus.Completed ? payment.SellerId : payment.BuyerId;
            var credited = await _db.AppUsers.Where(u => u.Id == recipient)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.DemoBalance, u => u.DemoBalance + amount));
            if (credited == 0)
                return Conflict("Не удалось найти счёт получателя. Заказ остался открытым.");
        }
        await transaction.CommitAsync();

        return RedirectToAction(nameof(Details), new { id });
    }
}
