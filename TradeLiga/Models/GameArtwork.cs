namespace TradeLiga.Models;

public static class GameArtwork
{
    public static (string Theme, string Symbol) For(string game) => game switch
    {
        "Minecraft" => ("moss", "◆"),
        "Stardew Valley" => ("sun", "✿"),
        "Dota 2" => ("ember", "✦"),
        "Terraria" => ("lagoon", "✧"),
        "Rocket League" => ("volt", "↗"),
        "Factorio" => ("copper", "⚙"),
        _ => ("iris", "◈")
    };
}
