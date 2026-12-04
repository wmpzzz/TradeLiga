using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeLiga.Data;
using TradeLiga.Models;
using TradeLiga.Services;

namespace TradeLiga.Controllers;

[Authorize(Roles = "Moderator,Administrator")]
public class GameCategoriesController(ApplicationDbContext db, GameCatalog catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create() => await catalog.CanStoreCategoriesAsync()
        ? View(new NewGameCategory()) : StorageUnavailable();

    private ViewResult StorageUnavailable()
    {
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        ViewData["StorageUnavailable"] = true;
        return View("Create", new NewGameCategory());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadedImage.MaxBytes + 1024 * 1024)]
    public async Task<IActionResult> Create(NewGameCategory input)
    {
        if (!await catalog.CanStoreCategoriesAsync()) return StorageUnavailable();
        var name = input.Name?.Trim() ?? "";
        if (name.Contains('·') || name.Any(char.IsControl))
            ModelState.AddModelError(nameof(input.Name), "Уберите разделитель «·» и управляющие символы.");
        if (!ModelState.IsValid) return View(input);
        var existing = await catalog.FindAsync(name);
        if (existing?.Artwork != null || existing?.UploadId != null)
        {
            ModelState.AddModelError(nameof(input.Name), "Такая категория уже существует.");
            return View(input);
        }
        // Preserve the spelling used by existing offers when adding their first category cover.
        name = existing?.Name ?? name;
        try
        {
            using var image = UploadedImage.Read(input.Cover!);
            db.GameCategories.Add(new GameCategory
            {
                Name = name, NormalizedName = name.ToUpperInvariant(), Cover = image.EncodeJpeg(1000)
            });
            await db.SaveChangesAsync();
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(input.Cover), ex.Message);
            return View(input);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_GameCategories_NormalizedName" })
        {
            ModelState.AddModelError(nameof(input.Name), "Такая категория уже существует.");
            return View(input);
        }
        return RedirectToAction("Index", "Lots", new { game = name });
    }

    [HttpGet, AllowAnonymous, ResponseCache(Duration = 86400)]
    public async Task<IActionResult> Cover(int id)
    {
        if (!await catalog.CanStoreCategoriesAsync()) return NotFound();
        var cover = await db.GameCategories.Where(g => g.Id == id).Select(g => g.Cover).SingleOrDefaultAsync();
        return cover == null ? NotFound() : File(cover, "image/jpeg");
    }
}
