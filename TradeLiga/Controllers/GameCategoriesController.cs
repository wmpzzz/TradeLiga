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
    public async Task<IActionResult> Edit(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return NotFound();
        if (!await catalog.CanWriteProfilesAsync()) return StorageUnavailable();
        var game = await catalog.FindAsync(name);
        if (game == null) return NotFound();
        ViewData["CategoryId"] = game.UploadId;
        if (!game.UploadId.HasValue) ViewData["EditName"] = game.Name;
        return View("Create", new NewGameCategory
        {
            Name = game.Name, Description = game.Description ?? "",
            Genre = game.Genre, Developer = game.Developer, ReleasedOn = game.ReleasedOn
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? lotId, string? name, int? id)
    {
        if (!await catalog.CanWriteProfilesAsync()) return StorageUnavailable();
        if (lotId.HasValue)
        {
            name = await ProposalName(lotId.Value);
            if (name == null) return RedirectToAction("Index", "Moderation");
        }
        ViewData["LotId"] = lotId;
        if (!id.HasValue) return View(new NewGameCategory { Name = name ?? "" });
        var profile = await db.GameCategories.Where(g => g.Id == id)
            .Select(g => new NewGameCategory { Name = g.Name, Description = g.Description ?? "",
                Genre = g.Genre, Developer = g.Developer, ReleasedOn = g.ReleasedOn }).SingleOrDefaultAsync();
        ViewData["CategoryId"] = id;
        return profile == null ? NotFound() : View(profile);
    }

    private async Task<string?> ProposalName(int lotId)
    {
        var title = await db.Lots.Where(l => l.Id == lotId && l.Status == LotStatus.Pending)
            .Select(l => l.Title).SingleOrDefaultAsync();
        return title == null ? null : await catalog.ProposedCategoryAsync(title);
    }

    private ViewResult StorageUnavailable()
    {
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        ViewData["StorageUnavailable"] = true;
        return View("Create", new NewGameCategory());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadedImage.MaxBytes + 1024 * 1024)]
    public async Task<IActionResult> Create(NewGameCategory input, int? lotId, int? id, [FromQuery] string? editName)
    {
        if (!await catalog.CanWriteProfilesAsync()) return StorageUnavailable();
        ViewData["LotId"] = lotId;
        ViewData["CategoryId"] = id;
        ViewData["EditName"] = editName;
        var name = input.Name?.Trim() ?? "";
        if (editName != null && (lotId.HasValue || id.HasValue || editName != name || await catalog.FindAsync(editName) == null))
            return BadRequest();
        if (lotId.HasValue && (id.HasValue || await ProposalName(lotId.Value) != name))
            return RedirectToAction("Index", "Moderation");
        if (name.Contains('·') || name.Any(char.IsControl))
            ModelState.AddModelError(nameof(input.Name), "Уберите разделитель «·» и управляющие символы.");
        if (!id.HasValue && editName == null && input.Cover == null)
            ModelState.AddModelError(nameof(input.Cover), "Выберите обложку игры.");
        if (new[] { input.Description, input.Genre, input.Developer }.Any(s => s?.Contains('\0') == true))
            ModelState.AddModelError("", "Уберите недопустимый символ из сведений об игре.");
        if (!ModelState.IsValid) return View(input);
        var existing = await catalog.FindAsync(name);
        if (!id.HasValue && (existing?.UploadId != null || (existing?.Artwork != null && editName == null)))
        {
            ModelState.AddModelError(nameof(input.Name), "Такая категория уже существует.");
            return View(input);
        }
        // Preserve the spelling used by existing offers when adding their first category cover.
        name = existing?.Name ?? name;
        try
        {
            byte[]? cover = null;
            if (input.Cover != null)
            {
                using var image = UploadedImage.Read(input.Cover);
                cover = image.EncodeJpeg(1000);
            }
            GameCategory category;
            if (id.HasValue)
            {
                var stored = await db.GameCategories.FindAsync(id.Value);
                if (stored == null || stored.Name != name) return NotFound();
                category = stored;
                if (cover != null) category.Cover = cover;
            }
            else
            {
                // An empty cover keeps the catalog artwork for a text-only edit.
                category = new GameCategory { Name = name, NormalizedName = name.ToUpperInvariant(), Cover = cover ?? [] };
                db.GameCategories.Add(category);
            }
            category.Description = input.Description.Trim();
            category.Genre = input.Genre?.Trim();
            category.Developer = input.Developer?.Trim();
            category.ReleasedOn = input.ReleasedOn;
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
        if (lotId.HasValue)
        {
            TempData["CategoryApproved"] = name;
            return RedirectToAction("Index", "Moderation");
        }
        return RedirectToAction("Index", "Lots", new { game = name });
    }

    [HttpGet, AllowAnonymous, ResponseCache(Duration = 0)]
    public async Task<IActionResult> Cover(int id)
    {
        if (!await catalog.CanStoreCategoriesAsync()) return NotFound();
        var cover = await db.GameCategories.Where(g => g.Id == id).Select(g => g.Cover).SingleOrDefaultAsync();
        return cover is { Length: > 0 } ? File(cover, "image/jpeg") : NotFound();
    }
}
