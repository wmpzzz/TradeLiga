using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace TradeLiga.Models;

public static class AppAuth
{
    public static ClaimsPrincipal CreatePrincipal(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Nickname),
            new(ClaimTypes.Email, user.Email),
            new("roles_mask", ((int)user.Roles).ToString())
        };

        if (user.SessionStamp.HasValue)
            claims.Add(new Claim("session_stamp", user.SessionStamp.Value.ToString()));

        foreach (var role in new[] { SiteRole.Buyer, SiteRole.Seller, SiteRole.Moderator, SiteRole.Administrator })
        {
            if (user.Roles.HasFlag(role))
                claims.Add(new Claim(ClaimTypes.Role, role.ToString()));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}
