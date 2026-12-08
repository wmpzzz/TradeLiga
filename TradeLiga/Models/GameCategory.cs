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
    [MaxLength(700)] public string? Description { get; set; }
    [MaxLength(100)] public string? Genre { get; set; }
    [MaxLength(100)] public string? Developer { get; set; }
    public DateOnly? ReleasedOn { get; set; }
}

public record CatalogGame(string Name, string? Artwork = null, int? UploadId = null,
    string? Description = null, string? Genre = null, string? Developer = null, DateOnly? ReleasedOn = null,
    bool HasUploadedCover = false)
{
    public static string? FromLotTitle(string title)
    {
        var index = title.IndexOf(" · ", StringComparison.Ordinal);
        return index > 0 ? title[..index] : null;
    }

    public string? ImageUrl(IUrlHelper url, bool banner = false) => HasUploadedCover && UploadId is int id
        ? url.Action("Cover", "GameCategories", new { id })
        : Artwork is null ? null : url.Content($"~/images/games/{Artwork}-{(banner ? "banner" : "cover")}.webp");
}

public class NewGameCategory
{
    [Required(ErrorMessage = "Введите название игры."), StringLength(96, ErrorMessage = "Название должно быть не длиннее 96 символов.")]
    public string Name { get; set; } = "";

    public IFormFile? Cover { get; set; }
    [Required(ErrorMessage = "Добавьте краткое описание."), StringLength(700)]
    public string Description { get; set; } = "";
    [StringLength(100)] public string? Genre { get; set; }
    [StringLength(100)] public string? Developer { get; set; }
    public DateOnly? ReleasedOn { get; set; }
}
