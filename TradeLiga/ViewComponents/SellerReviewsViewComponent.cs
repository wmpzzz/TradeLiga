using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.ViewComponents;

public class SellerReviewsViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string sellerId, bool preview, int page = 1, int lotPage = 1)
    {
        var reviews = db.Reviews.AsNoTracking().Where(r => r.Order.Lot.SellerId == sellerId);
        var totals = await reviews.GroupBy(r => r.Order.Lot.SellerId)
            .Select(g => new { Count = g.Count(), Average = g.Average(r => r.Rating) }).SingleOrDefaultAsync();
        var query = from review in reviews
                    join buyer in db.AppUsers on review.Order.BuyerId equals buyer.Id
                    orderby review.CreatedAtUtc descending, review.OrderId descending
                    select new SellerReview(buyer.Nickname, review.Order.Lot.Title, review.Rating, review.Comment, review.CreatedAtUtc);
        var count = totals?.Count ?? 0;
        var pageSize = preview ? 3 : 12;
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = preview ? 1 : Math.Clamp(page, 1, pages);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new SellerReviews(sellerId, count, totals?.Average ?? 0, items, preview, page, pages, lotPage));
    }
}
