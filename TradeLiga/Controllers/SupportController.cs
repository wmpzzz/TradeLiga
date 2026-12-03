using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SupportController(ApplicationDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private IQueryable<SupportTicket> VisibleTickets => User.IsInRole(nameof(SiteRole.Administrator))
        ? db.SupportTickets : db.SupportTickets.Where(t => t.OwnerId == UserId);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var tickets = await VisibleTickets.AsNoTracking()
            .OrderBy(t => t.Status).ThenByDescending(t => t.UpdatedAtUtc).ThenByDescending(t => t.Id)
            .ToListAsync();
        return View(tickets);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? orderId)
    {
        if (orderId is null) return View(new TicketInput());
        var admin = User.IsInRole(nameof(SiteRole.Administrator));
        var order = await db.Orders.Where(o => o.Id == orderId &&
            (admin || o.BuyerId == UserId || o.Lot.SellerId == UserId))
            .Select(o => new { o.Id, o.Lot.Title }).SingleOrDefaultAsync();
        if (order is null) return NotFound();
        return View(new TicketInput { Body = $"Сделка №{order.Id} · {order.Title}\n" });
    }

    [HttpPost]
    public async Task<IActionResult> Create(TicketInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Subject) && !string.IsNullOrWhiteSpace(input.Body))
        {
            var firstLine = input.Body.Trim().Split('\n', 2)[0].Trim();
            input.Subject = string.Concat(firstLine.EnumerateRunes().Take(50).Select(r => r.ToString()));
            ModelState.Remove(nameof(input.Subject));
        }
        if (!ModelState.IsValid)
            return View(input);
        if (input.Subject.Contains('\0') || input.Body.Contains('\0'))
            ModelState.AddModelError("", "Удалите недопустимые символы.");
        if (!ModelState.IsValid)
            return View(input);

        var ticket = new SupportTicket { Subject = input.Subject.Trim(), OwnerId = UserId };
        ticket.Replies.Add(new SupportReply { AuthorId = UserId, Body = input.Body.Trim() });
        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { ticket.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, bool fragment = false)
    {
        var ticket = await VisibleTickets.AsNoTracking().Include(t => t.Replies.OrderBy(r => r.Id)).ThenInclude(r => r.Author)
            .SingleOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();
        return fragment ? PartialView("_Replies", ticket) : View(ticket);
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? body)
    {
        var ticket = VisibleTickets.Where(t => t.Id == id);
        if (!await ticket.AnyAsync())
            return NotFound();

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 2000 || text.Contains('\0'))
        {
            TempData["Error"] = "Введите сообщение длиной от 1 до 2000 символов.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var authorId = UserId;
        var changed = await ticket.Where(t => t.Status != TicketStatus.Closed)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.UpdatedAtUtc, DateTime.UtcNow)
                .SetProperty(t => t.Status, t => t.OwnerId == authorId ? TicketStatus.AwaitingSupport : TicketStatus.Answered));
        if (changed == 0)
        {
            TempData["Error"] = "Обращение уже закрыто.";
            return RedirectToAction(nameof(Details), new { id });
        }

        db.Add(new SupportReply { SupportTicketId = id, AuthorId = authorId, Body = text });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = nameof(SiteRole.Administrator))]
    public async Task<IActionResult> Close(int id)
    {
        await db.SupportTickets.Where(t => t.Id == id && t.Status != TicketStatus.Closed)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.Status, TicketStatus.Closed)
                .SetProperty(t => t.UpdatedAtUtc, DateTime.UtcNow));
        return RedirectToAction(nameof(Details), new { id });
    }
}
