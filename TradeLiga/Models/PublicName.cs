namespace TradeLiga.Models;

public static class PublicName
{
    public static string For(string id, string role) => $"{role} №{id[..Math.Min(id.Length, 8)]}";
}
