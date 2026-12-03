using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.ViewComponents;

public class LotGridViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(List<Lot> lots)
    {
        var sellerIds = lots.Select(l => l.SellerId).Distinct().ToArray();
        var scores = db.Reviews.Where(r => sellerIds.Contains(r.Order.Lot.SellerId))
            .GroupBy(r => r.Order.Lot.SellerId)
            .Select(g => new { SellerId = g.Key, Average = g.Average(r => r.Rating), Count = g.Count() });
        var sellers = await (from user in db.AppUsers
                             where sellerIds.Contains(user.Id)
                             join score in scores on user.Id equals score.SellerId into matches
                             from score in matches.DefaultIfEmpty()
                             select new { user.Id, user.Nickname, Average = (double?)score.Average, Count = (int?)score.Count })
            .ToDictionaryAsync(s => s.Id);
        var cards = lots.Select(lot =>
        {
            var seller = sellers.GetValueOrDefault(lot.SellerId);
            return new LotCard(lot, seller?.Nickname ?? "Продавец", seller?.Average, seller?.Count ?? 0);
        }).ToList();
        return View(cards);
    }
}
