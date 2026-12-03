using Microsoft.EntityFrameworkCore;

namespace TradeLiga.Models;

[PrimaryKey(nameof(LotId), nameof(Position))]
public class LotPhoto
{
    public int LotId { get; set; }
    public Lot Lot { get; set; } = null!;
    public int Position { get; set; }
    public byte[] Picture { get; set; } = [];
    public byte[] Thumbnail { get; set; } = [];
}
