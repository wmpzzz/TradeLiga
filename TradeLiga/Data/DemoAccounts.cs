using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Models;

namespace TradeLiga.Data;

public static class DemoAccounts
{
    public static async Task CreateAsync(ApplicationDbContext db, IPasswordHasher<AppUser> hasher)
    {
        (string Email, string Nickname, SiteRole Roles)[] accounts =
        [
            ("buyer@test.com", "DemoBuyer", SiteRole.Buyer),
            ("seller@test.com", "DemoSeller", SiteRole.Buyer | SiteRole.Seller),
            ("moderator@test.com", "DemoModerator", SiteRole.Buyer | SiteRole.Moderator),
            ("admin@test.com", "DemoAdmin", SiteRole.Buyer | SiteRole.Administrator)
        ];
        var results = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE \"AppUsers\" IN SHARE ROW EXCLUSIVE MODE");
        foreach (var (email, nickname, roles) in accounts)
        {
            var normalizedEmail = email.ToUpperInvariant();
            var normalizedNickname = nickname.ToUpperInvariant();
            if (await db.AppUsers.AnyAsync(u => u.NormalizedEmail == normalizedEmail || u.NormalizedNickname == normalizedNickname))
            {
                results.Add($"{email} — пропущен, адрес или ник уже занят.");
                continue;
            }

            var user = new AppUser
            {
                Email = email, NormalizedEmail = normalizedEmail, Nickname = nickname,
                NormalizedNickname = normalizedNickname, Roles = roles, EmailConfirmed = true
            };
            var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
            user.PasswordHash = hasher.HashPassword(user, password);
            db.AppUsers.Add(user);
            results.Add($"{email} · {roles} · пароль: {password}");
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        foreach (var line in results) Console.WriteLine(line);
    }
}
