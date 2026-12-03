using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Data;
using TradeLiga.Models;

var importDemoLots = args is ["--seed-demo-lots"];
var createDemoAccounts = args is ["--seed-demo-accounts"];
var builder = WebApplication.CreateBuilder(importDemoLots || createDemoAccounts ? Array.Empty<string>() : args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Events.OnValidatePrincipal = async context =>
        {
            var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var user = id is null ? null : await db.AppUsers.FindAsync(id);
            if (user is null || user.IsBlocked)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            if (context.Principal?.FindFirst("roles_mask")?.Value != ((int)user.Roles).ToString()
                || context.Principal?.Identity?.Name != user.Nickname)
            {
                context.ReplacePrincipal(AppAuth.CreatePrincipal(user));
                context.ShouldRenew = true;
            }
        };
    });
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<TradeLiga.Services.RegistrationMail>();
builder.Services.AddControllersWithViews();

var app = builder.Build();

if (createDemoAccounts)
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Учебные аккаунты создаются в среде Development.");
    await using var scope = app.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    await DemoAccounts.CreateAsync(services.GetRequiredService<ApplicationDbContext>(),
        services.GetRequiredService<IPasswordHasher<AppUser>>());
    return;
}

if (importDemoLots)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var added = await DemoLots.ImportAsync(db);
    Console.WriteLine($"Добавлено учебных лотов: {added}.");
    return;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Lots}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
