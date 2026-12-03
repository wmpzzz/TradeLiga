using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TradeLiga.Models;

public class ProfilePhoto
{
    [Key, ForeignKey(nameof(User))]
    public string UserId { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public byte[] Picture { get; set; } = [];
}
