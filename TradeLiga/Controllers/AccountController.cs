using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

namespace TradeLiga.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public AccountController(ApplicationDbContext db, IPasswordHasher<AppUser> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register() => View(new RegisterInput());

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterInput input)
    {
        if (!ModelState.IsValid)
            return View(input);

        var email = input.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await _db.AppUsers.AnyAsync(u => u.NormalizedEmail == normalizedEmail))
        {
            ModelState.AddModelError(nameof(input.Email), "Этот адрес уже зарегистрирован");
            return View(input);
        }

        var user = new AppUser
        {
            Nickname = input.Nickname,
            NormalizedNickname = input.Nickname.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            Roles = SiteRole.Buyer
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, input.Password);
        _db.AppUsers.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505", ConstraintName: "IX_AppUsers_NormalizedNickname" })
        {
            ModelState.AddModelError(nameof(input.Nickname), "Этот ник уже занят");
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505", ConstraintName: "IX_AppUsers_NormalizedEmail" })
        {
            ModelState.AddModelError(nameof(input.Email), "Этот адрес уже зарегистрирован");
            return View(input);
        }

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            AppAuth.CreatePrincipal(user));
        return RedirectToAction("Index", "Lots")!;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginInput { ReturnUrl = returnUrl });

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginInput input)
    {
        if (!ModelState.IsValid)
            return View(input);

        var normalizedEmail = input.Email.Trim().ToUpperInvariant();
        var user = await _db.AppUsers.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
        var now = DateTime.UtcNow;

        if (user is null || user.IsBlocked || user.LockoutUntilUtc > now)
        {
            ModelState.AddModelError(string.Empty, "Не удалось войти. Проверьте данные или попробуйте позже.");
            return View(input);
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, input.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutUntilUtc = now.AddMinutes(15);
                user.FailedLoginCount = 0;
            }
            await _db.SaveChangesAsync();
            ModelState.AddModelError(string.Empty, "Не удалось войти. Проверьте данные или попробуйте позже.");
            return View(input);
        }

        user.FailedLoginCount = 0;
        user.LockoutUntilUtc = null;
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, input.Password);
        await _db.SaveChangesAsync();

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            AppAuth.CreatePrincipal(user));

        if (!string.IsNullOrEmpty(input.ReturnUrl) && Url.IsLocalUrl(input.ReturnUrl))
            return LocalRedirect(input.ReturnUrl);
        return RedirectToAction("Index", "Lots")!;
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Lots")!;
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}
