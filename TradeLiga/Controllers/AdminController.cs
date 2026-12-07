using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize(Roles = nameof(SiteRole.Administrator))]
public class AdminController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Users()
    {
        var users = await db.AppUsers.OrderByDescending(u => u.SellerRequestId.HasValue).ThenBy(u => u.NormalizedEmail)
            .Select(u => new AdminUserRow(u.Id, u.Email, u.Nickname, u.Roles, u.SellerRequestId)).ToListAsync();
        return View(users);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewSeller(Guid requestId, bool approve, string? reason)
    {
        if (requestId == Guid.Empty || !ModelState.IsValid) return ConflictFeedback();
        var note = reason?.Trim();
        if (!approve && (string.IsNullOrEmpty(note) || note.Length > 400 || note.Contains('\0')))
            return Feedback("Укажите причину отказа длиной до 400 символов.", false);
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var changed = await db.AppUsers.Where(u => u.SellerRequestId == requestId && u.Id != actorId && !u.IsBlocked)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.Roles, u => approve ? u.Roles | SiteRole.Seller : u.Roles)
                .SetProperty(u => u.SellerRequestId, (Guid?)null)
                .SetProperty(u => u.SellerRequestFeedback, approve ? null : note));
        return changed == 1 ? Feedback(approve ? "Заявка одобрена." : "Отказ отправлен покупателю.", true) : ConflictFeedback();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRoles(string id, SiteRole? originalRoles, SiteRole[] roles)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actorId is null || actorId == id)
            return Forbid();

        if (!ModelState.IsValid || originalRoles is null || roles.Length == 0 ||
            roles.Any(role => role is not (SiteRole.Buyer or SiteRole.Seller or SiteRole.Moderator or SiteRole.Administrator)))
            return Feedback("Выберите хотя бы одну роль из списка.", false);

        var selected = roles.Aggregate(SiteRole.None, (mask, role) => mask | role);
        // Recheck the acting administrator in the same transaction as the update.
        // Two administrators cannot simultaneously remove each other's access.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (!await db.AppUsers.AnyAsync(u => u.Id == actorId && !u.IsBlocked &&
                    (u.Roles & SiteRole.Administrator) == SiteRole.Administrator))
                return Forbid();

            var canSell = (selected & (SiteRole.Seller | SiteRole.Administrator)) != 0;
            var changed = await db.AppUsers.Where(u => u.Id == id && u.Roles == originalRoles.Value)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.Roles, selected)
                    .SetProperty(u => u.SellerRequestId, u => canSell ? null : u.SellerRequestId)
                    .SetProperty(u => u.SellerRequestFeedback, u => canSell ? null : u.SellerRequestFeedback));
            await transaction.CommitAsync();
            return changed == 1 ? Feedback("Роли сохранены.", true) : ConflictFeedback();
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
        {
            return ConflictFeedback();
        }
    }

    private IActionResult ConflictFeedback() =>
        Feedback("Список пользователей изменился. Проверьте актуальные роли и повторите сохранение.", false);

    private IActionResult Feedback(string message, bool success)
    {
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Users));
    }
}
