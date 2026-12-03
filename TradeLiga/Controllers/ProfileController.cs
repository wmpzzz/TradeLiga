using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Services;

namespace TradeLiga.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ProfileController(ApplicationDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewData["Balance"] = await db.AppUsers.Where(u => u.Id == UserId).Select(u => u.DemoBalance).SingleAsync();
        return View(await db.ProfilePhotos.AnyAsync(p => p.UserId == UserId));
    }

    [HttpGet]
    public async Task<IActionResult> Photo()
    {
        var bytes = await db.ProfilePhotos.Where(p => p.UserId == UserId)
            .Select(p => p.Picture).SingleOrDefaultAsync();
        return bytes is null ? NotFound() : File(bytes, "image/jpeg");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(UploadedImage.MaxBytes + 1024 * 1024)]
    public async Task<IActionResult> ChangePhoto(IFormFile? photo)
    {
        if (photo is null)
            TempData["ProfileError"] = "Выберите файл с изображением.";
        else
        {
            try
            {
                using var image = UploadedImage.Read(photo);
                var picture = image.EncodeJpeg(320);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "ProfilePhotos" ("UserId", "Picture") VALUES ({UserId}, {picture})
                    ON CONFLICT ("UserId") DO UPDATE SET "Picture" = EXCLUDED."Picture"
                    """);
                TempData["ProfileSuccess"] = "Фото профиля обновлено.";
            }
            catch (InvalidDataException ex)
            {
                TempData["ProfileError"] = ex.Message;
            }
        }
        return RedirectToAction(nameof(Index));
    }
}
