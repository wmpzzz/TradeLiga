using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Orders/{id:int}/Chat")]
public class OrderChatController(ApplicationDbContext db) : Controller
{
    private const int PageSize = 50;

    private IQueryable<Order> AccessibleOrder(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var orders = db.Orders.AsNoTracking().Where(o => o.Id == id);
        return User.IsInRole(nameof(SiteRole.Administrator))
            ? orders
            : orders.Where(o => o.BuyerId == userId || o.Lot.SellerId == userId);
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int id, int? before, bool fragment = false)
    {
        var order = await AccessibleOrder(id).Include(o => o.Lot).SingleOrDefaultAsync();
        if (order is null)
            return NotFound();

        if (!fragment)
        {
            var sellerViewing = order.Lot.SellerId == User.FindFirstValue(ClaimTypes.NameIdentifier);
            var peerId = sellerViewing ? order.BuyerId : order.Lot.SellerId;
            ViewData["PeerName"] = await db.AppUsers.Where(u => u.Id == peerId).Select(u => u.Nickname).SingleOrDefaultAsync()
                ?? (sellerViewing ? "Покупатель" : "Продавец");
        }
        var query = db.OrderMessages.AsNoTracking().Include(m => m.Sender).Where(m => m.OrderId == id);
        if (before.HasValue)
            query = query.Where(m => m.Id < before.Value);
        var messages = await query.OrderByDescending(m => m.Id).Take(PageSize + 1).ToListAsync();
        bool hasEarlier = messages.Count > PageSize;
        if (hasEarlier)
            messages.RemoveAt(PageSize);
        messages.Reverse();
        var page = new OrderChatPage(order, messages, hasEarlier, before);
        return fragment ? PartialView("_Messages", page) : View(page);
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int id, string? body, Guid submissionId)
    {
        if (!await AccessibleOrder(id).AnyAsync())
            return NotFound();

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > OrderMessage.MaxLength || submissionId == Guid.Empty ||
            text.Contains('\0'))
        {
            TempData["ChatError"] = "Введите сообщение длиной от 1 до 2000 символов.";
            return RedirectToAction(nameof(Index), new { id });
        }

        db.OrderMessages.Add(new OrderMessage
        {
            OrderId = id, SenderId = User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Body = text, SubmissionId = submissionId
        });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_OrderMessages_OrderId_SenderId_SubmissionId" })
        {
            // The previous submission of this form already saved the message.
        }
        return RedirectToAction(nameof(Index), new { id });
    }
}
