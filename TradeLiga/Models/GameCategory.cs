using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

[Index(nameof(NormalizedName), IsUnique = true)]
public class GameCategory
{
    public int Id { get; set; }
    [MaxLength(96)] public required string Name { get; set; }
    [MaxLength(96)] public required string NormalizedName { get; set; }
    public required byte[] Cover { get; set; }
}

public record CatalogGame(string Name, string? Artwork = null, int? UploadId = null)
{
    public string? ImageUrl(IUrlHelper url, bool banner = false) => UploadId is int id
        ? url.Action("Cover", "GameCategories", new { id })
        : Artwork is null ? null : url.Content($"~/images/games/{Artwork}-{(banner ? "banner" : "cover")}.webp");
}

public class NewGameCategory
{
    [Required(ErrorMessage = "Введите название игры."), StringLength(96, ErrorMessage = "Название должно быть не длиннее 96 символов.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Выберите обложку игры.")]
    public IFormFile? Cover { get; set; }
}
