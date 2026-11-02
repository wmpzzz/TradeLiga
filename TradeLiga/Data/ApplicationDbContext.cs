using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TradeLiga.Models;

namespace TradeLiga.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext(options)
    {
        public DbSet<Lot> Lots => Set<Lot>();
        public DbSet<Order> Orders => Set<Order>();
    }
}
