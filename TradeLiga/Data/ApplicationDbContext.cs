using Microsoft.EntityFrameworkCore;
using TradeLiga.Models;

namespace TradeLiga.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<AppUser>().Property(user => user.DemoBalance)
                .HasDefaultValue(AppUser.StartingBalance).HasSentinel(-1m);
            builder.Entity<AppUser>().ToTable(t => t.HasCheckConstraint(
                "CK_AppUsers_DemoBalance", "\"DemoBalance\" >= 0"));
        }

        public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
        public DbSet<OrderMessage> OrderMessages => Set<OrderMessage>();
        public DbSet<Lot> Lots => Set<Lot>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<AppUser> AppUsers => Set<AppUser>();
    }
}
