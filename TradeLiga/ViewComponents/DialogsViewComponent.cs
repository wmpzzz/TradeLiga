using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.ViewComponents;

public class DialogsViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int page)
    {
        const int pageSize = 25;
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var orders =
            from order in db.Orders
            where order.BuyerId == userId || order.Lot.SellerId == userId
            from last in db.OrderMessages.Where(m => m.OrderId == order.Id)
                .OrderByDescending(m => m.Id).Take(1).DefaultIfEmpty()
            select new
            {
                order.Id,
                Kind = order.BuyerId == userId ? ConversationKind.Purchase : ConversationKind.Sale,
                PeerName = db.AppUsers.Where(u => u.Id == (order.BuyerId == userId ? order.Lot.SellerId : order.BuyerId)).Select(u => u.Nickname).FirstOrDefault(),
                Title = order.Lot.Title,
                Preview = last == null ? null : last.Body.Substring(0, 160),
                UpdatedAtUtc = last == null ? order.CreatedAtUtc : last.CreatedAtUtc
            };

        var admin = UserClaimsPrincipal.IsInRole(nameof(SiteRole.Administrator));
        var support = db.SupportTickets.Where(t => admin || t.OwnerId == userId)
            .Select(t => new
            {
                t.Id,
                Kind = ConversationKind.Support,
                PeerName = admin && t.OwnerId != userId ? t.Owner.Nickname : null,
                Title = t.Subject,
                Preview = t.Replies.OrderByDescending(r => r.Id)
                    .Select(r => r.Body.Substring(0, 160)).FirstOrDefault(),
                t.UpdatedAtUtc
            });

        var rows = await orders.Concat(support)
            .OrderByDescending(c => c.UpdatedAtUtc).ThenBy(c => c.Kind).ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1)
            .Select(c => new ConversationRow(c.Id, c.Kind, c.Title, c.Preview, c.UpdatedAtUtc, c.PeerName))
            .ToListAsync();
        var hasNext = rows.Count > pageSize;
        if (hasNext) rows.RemoveAt(pageSize);
        return View(new ChatInbox(rows, page, hasNext));
    }
}
