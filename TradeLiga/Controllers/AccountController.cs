using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;
using TradeLiga.Services;

namespace TradeLiga.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    private readonly RegistrationMail _mail;

    public AccountController(ApplicationDbContext db, IPasswordHasher<AppUser> passwordHasher, RegistrationMail mail)
    {
        _db = db;
        _mail = mail;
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
        if (_mail.Enabled)
        {
            if (await _db.AppUsers.AnyAsync(u => u.NormalizedNickname == user.NormalizedNickname))
            {
                ModelState.AddModelError(nameof(input.Nickname), "Этот ник уже занят");
                return View(input);
            }
            var (ticket, error) = await _mail.StartAsync(user, HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted);
            if (ticket is null)
            {
                ModelState.AddModelError("", error!);
                return View(input);
            }
            SetRegistrationCookie(ticket);
            return RedirectToAction(nameof(VerifyEmail));
        }
        return await FinishRegistration(user);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult VerifyEmail() => View();

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(string? code)
    {
        var user = _mail.Verify(Request.Cookies[RegistrationMail.Cookie], code, out var error);
        if (user is null)
        {
            ModelState.AddModelError("", error);
            return View();
        }
        Response.Cookies.Delete(RegistrationMail.Cookie, new CookieOptions { Path = "/Account", Secure = true });
        user.EmailConfirmed = true;
        return await FinishRegistration(user);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendCode()
    {
        var (ticket, error) = await _mail.ResendAsync(Request.Cookies[RegistrationMail.Cookie],
            HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted);
        if (ticket is null)
        {
            ModelState.AddModelError("", error!);
            return View("VerifyEmail");
        }
        SetRegistrationCookie(ticket);
        TempData["MailNotice"] = "Отправили новый код. Проверьте последнее письмо.";
        return RedirectToAction(nameof(VerifyEmail));
    }

    private void SetRegistrationCookie(string ticket) =>
        Response.Cookies.Append(RegistrationMail.Cookie, ticket, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax,
            Path = "/Account", MaxAge = RegistrationMail.Lifetime
        });

    private async Task<IActionResult> FinishRegistration(AppUser user)
    {
        var input = new RegisterInput { Email = user.Email, Nickname = user.Nickname };
        _db.AppUsers.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505", ConstraintName: "IX_AppUsers_NormalizedNickname" })
        {
            ModelState.AddModelError(nameof(input.Nickname), "Этот ник уже занят");
            return View("Register", input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505", ConstraintName: "IX_AppUsers_NormalizedEmail" })
        {
            ModelState.AddModelError(nameof(input.Email), "Этот адрес уже зарегистрирован");
            return View("Register", input);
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
