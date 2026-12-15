
using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Exceptions;

namespace ShelfFlow.Core.Persistence
{
    public sealed class AppDbContext(
        DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<User> Users => Set<User>();
        public DbSet<Business> Businesses => Set<Business>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<StockMovement> StockMovements => Set<StockMovement>();
        public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
        public DbSet<Reservation> Reservations => Set<Reservation>();
        public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
        public DbSet<InventoryException> InventoryExceptions => Set<InventoryException>();
        public DbSet<StaffInvitation> StaffInvitations=> Set<StaffInvitation>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            base.OnModelCreating(b);

            b.Entity<Business>(e =>
            {
                e.Property(x => x.Name)
                    .HasMaxLength(200)
                    .IsRequired();
            });

            b.Entity<User>(e =>
            {
                e.HasIndex(x => x.Email).IsUnique();

                e.Property(x => x.Email).HasMaxLength(256);
                e.Property(x => x.FullName).HasMaxLength(160);

                e.HasOne(x => x.Business)
                    .WithMany(x => x.Users)
                    .HasForeignKey(x => x.BusinessId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            b.Entity<UserPermission>(e =>
            {
                e.HasIndex(x => new { x.UserId, x.Permission }).IsUnique();

                e.HasOne(x => x.User)
                    .WithMany(x => x.Permissions)
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            b.Entity<StaffInvitation>(e =>
            {
                e.Property(x => x.TokenHash)
                    .HasMaxLength(64)
                    .IsRequired();

                e.HasIndex(x => x.TokenHash)
                    .IsUnique();

                e.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
    
}
