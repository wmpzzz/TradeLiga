using Microsoft.EntityFrameworkCore;
using TradeLiga.Models;

namespace TradeLiga.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<WalletRequest>().ToTable(t => t.HasCheckConstraint(
                "CK_WalletRequests_Amount", "\"Amount\" > 0"));
            builder.Entity<Review>().ToTable(t => t.HasCheckConstraint(
                "CK_Reviews_Rating", "\"Rating\" BETWEEN 1 AND 5"));
            builder.Entity<AppUser>().Property(user => user.DemoBalance)
                .HasDefaultValue(AppUser.StartingBalance).HasSentinel(-1m);
            builder.Entity<AppUser>().ToTable(t => t.HasCheckConstraint(
                "CK_AppUsers_DemoBalance", "\"DemoBalance\" >= 0"));
            builder.Entity<SupportTicket>().HasOne(t => t.Order).WithMany().HasForeignKey(t => t.OrderId)
                .OnDelete(DeleteBehavior.SetNull);
        }

        public IQueryable<AppUser> ActiveSellers => AppUsers.Where(u => !u.IsBlocked &&
            (u.Roles & (SiteRole.Seller | SiteRole.Administrator)) != 0);

        public IQueryable<Lot> AvailableLots => Lots.Where(l => l.Status == LotStatus.Approved &&
            ActiveSellers.Any(s => s.Id == l.SellerId));

        public DbSet<WalletRequest> WalletRequests => Set<WalletRequest>();
        public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
        public DbSet<Review> Reviews => Set<Review>();
        public DbSet<OrderMessage> OrderMessages => Set<OrderMessage>();
        public DbSet<ProfilePhoto> ProfilePhotos => Set<ProfilePhoto>();
        public DbSet<LotPhoto> LotPhotos => Set<LotPhoto>();
        public DbSet<GameCategory> GameCategories => Set<GameCategory>();
        public DbSet<Lot> Lots => Set<Lot>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<AppUser> AppUsers => Set<AppUser>();
    }
}
