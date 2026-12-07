namespace TradeLiga.Models;

public sealed record AdminUserRow(string Id, string Email, string Nickname, SiteRole Roles, Guid? SellerRequestId);
