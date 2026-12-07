using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class WalletController(ApplicationDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var balance = await db.AppUsers.Where(u => u.Id == UserId).Select(u => u.DemoBalance).SingleAsync();
        var recent = await db.WalletRequests.AsNoTracking().Where(r => r.UserId == UserId)
            .OrderByDescending(r => r.CreatedAtUtc).ThenBy(r => r.Id).Take(30).ToListAsync();
        return View(new WalletPage(balance, recent));
    }

    [HttpPost]
    public async Task<IActionResult> Create(Guid token, WalletKind? kind, string? amount)
    {
        var value = amount?.Trim().Replace(',', '.');
        if (!ModelState.IsValid || token == Guid.Empty || kind is not (WalletKind.Deposit or WalletKind.Withdrawal) ||
            value is null || value.Length > 13 ||
            !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var sum) ||
            sum < 0.01m || sum > 9999999999.99m || decimal.Round(sum, 2) != sum)
        {
            TempData["WalletError"] = "Введите положительную сумму в рублях с точностью до копеек.";
            return RedirectToAction(nameof(Index));
        }

        var owner = UserId;
        await using var tx = await db.Database.BeginTransactionAsync();
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "WalletRequests" ("Id", "UserId", "Kind", "Amount", "Status", "CreatedAtUtc")
            VALUES ({token}, {owner}, {(int)kind.Value}, {sum}, {(int)WalletStatus.Pending}, {DateTime.UtcNow})
            ON CONFLICT ("Id") DO NOTHING
            """);
        if (inserted == 0)
        {
            TempData["WalletError"] = "Эта форма уже отправлена. Проверьте последние заявки.";
            return RedirectToAction(nameof(Index));
        }
        if (kind == WalletKind.Withdrawal)
        {
            var reserved = await db.AppUsers.Where(u => u.Id == owner && !u.IsBlocked && u.DemoBalance >= sum)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.DemoBalance, u => u.DemoBalance - sum));
            if (reserved == 0)
            {
                TempData["WalletError"] = "На балансе недостаточно средств для вывода.";
                return RedirectToAction(nameof(Index));
            }
        }
        await tx.CommitAsync();
        TempData["WalletNotice"] = kind == WalletKind.Withdrawal
            ? "Заявка на вывод принята. Сумма зарезервирована." : "Заявка на пополнение принята.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = nameof(SiteRole.Administrator))]
    public async Task<IActionResult> Queue()
    {
        var requests = await db.WalletRequests.AsNoTracking().Include(r => r.User)
            .Where(r => r.Status == WalletStatus.Pending).OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id)
            .Take(50).ToListAsync();
        return View(requests);
    }

    [HttpPost, Authorize(Roles = nameof(SiteRole.Administrator))]
    public async Task<IActionResult> Review(Guid id, bool? approve)
    {
        if (!ModelState.IsValid || approve is null) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync();
        var pending = db.WalletRequests.Where(r => r.Id == id && r.Status == WalletStatus.Pending);
        var request = await pending.AsNoTracking().SingleOrDefaultAsync();
        var status = approve.Value ? WalletStatus.Completed : WalletStatus.Declined;
        if (request is null || await pending.ExecuteUpdateAsync(set => set.SetProperty(r => r.Status, status)
            .SetProperty(r => r.ReviewedAtUtc, DateTime.UtcNow).SetProperty(r => r.ReviewedById, UserId)) == 0)
        {
            TempData["WalletNotice"] = "Заявка уже обработана или недоступна.";
            return RedirectToAction(nameof(Queue));
        }
        if ((request.Kind == WalletKind.Deposit && approve.Value) ||
            (request.Kind == WalletKind.Withdrawal && !approve.Value))
        {
            await db.AppUsers.Where(u => u.Id == request.UserId)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.DemoBalance, u => u.DemoBalance + request.Amount));
        }
        await tx.CommitAsync();
        TempData["WalletNotice"] = approve.Value ? "Заявка подтверждена." : "Заявка отклонена.";
        return RedirectToAction(nameof(Queue));
    }
}
