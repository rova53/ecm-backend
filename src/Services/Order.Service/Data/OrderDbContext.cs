using Order.Service.Models;
using BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Order.Service.Data;

public class OrderDbContext : BaseDbContext
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

    public DbSet<Models.Order> Orders { get; set; }
    public DbSet<OrderItem> OrderItems { get; set; }
    public DbSet<UserAddress> UserAddresses { get; set; }
    public DbSet<ProcessedMessage> ProcessedMessages { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Models.Order>(entity =>
        {
            entity.HasIndex(e => e.OrderNumber).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.TenantId);
            entity.HasIndex(e => e.Status);

            entity.Property(e => e.Subtotal).HasPrecision(18, 2);
            entity.Property(e => e.ShippingCost).HasPrecision(18, 2);
            entity.Property(e => e.TaxAmount).HasPrecision(18, 2);
            entity.Property(e => e.Total).HasPrecision(18, 2);

            // Owned entities pour les adresses
            entity.OwnsOne(e => e.ShippingAddress, sa =>
            {
                sa.Property(a => a.FirstName).HasMaxLength(100);
                sa.Property(a => a.LastName).HasMaxLength(100);
                sa.Property(a => a.Street).HasMaxLength(200);
                sa.Property(a => a.City).HasMaxLength(100);
                sa.Property(a => a.State).HasMaxLength(100);
                sa.Property(a => a.ZipCode).HasMaxLength(20);
                sa.Property(a => a.Country).HasMaxLength(100);
                sa.Property(a => a.Phone).HasMaxLength(20);
            });

            entity.OwnsOne(e => e.BillingAddress, ba =>
            {
                ba.Property(a => a.FirstName).HasMaxLength(100);
                ba.Property(a => a.LastName).HasMaxLength(100);
                ba.Property(a => a.Street).HasMaxLength(200);
                ba.Property(a => a.City).HasMaxLength(100);
                ba.Property(a => a.State).HasMaxLength(100);
                ba.Property(a => a.ZipCode).HasMaxLength(20);
                ba.Property(a => a.Country).HasMaxLength(100);
                ba.Property(a => a.Phone).HasMaxLength(20);
            });
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.Property(e => e.Price).HasPrecision(18, 2);
            entity.Ignore(e => e.Subtotal);

            entity.HasOne(e => e.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserAddress>(entity =>
        {
            entity.ToTable("UserAddresses");
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => new { e.UserId, e.IsDefault });

            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);
            entity.Property(e => e.Street).HasMaxLength(200);
            entity.Property(e => e.City).HasMaxLength(100);
            entity.Property(e => e.State).HasMaxLength(100);
            entity.Property(e => e.ZipCode).HasMaxLength(20);
            entity.Property(e => e.Country).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(20);
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasIndex(e => e.MessageId).IsUnique();
            entity.HasIndex(e => e.Topic);
            entity.Property(e => e.MessageId).HasMaxLength(100);
            entity.Property(e => e.Topic).HasMaxLength(100);
        });

        // Seed data
        SeedData(modelBuilder);
    }

    private void SeedData(ModelBuilder modelBuilder)
    {
        // Seed 5 adresses pour un utilisateur test
        var testUserId = "test-user-id-123";

        var addresses = new[]
        {
            new UserAddress
            {
                Id = Guid.NewGuid(),
                UserId = testUserId,
                Type = AddressType.Shipping,
                FirstName = "Jean",
                LastName = "Dupont",
                Street = "123 Rue de la Paix",
                City = "Paris",
                State = "Île-de-France",
                ZipCode = "75001",
                Country = "France",
                Phone = "+33612345678",
                IsDefault = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new UserAddress
            {
                Id = Guid.NewGuid(),
                UserId = testUserId,
                Type = AddressType.Billing,
                FirstName = "Jean",
                LastName = "Dupont",
                Street = "123 Rue de la Paix",
                City = "Paris",
                State = "Île-de-France",
                ZipCode = "75001",
                Country = "France",
                Phone = "+33612345678",
                IsDefault = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new UserAddress
            {
                Id = Guid.NewGuid(),
                UserId = testUserId,
                Type = AddressType.Shipping,
                FirstName = "Marie",
                LastName = "Martin",
                Street = "456 Avenue des Champs",
                City = "Lyon",
                State = "Auvergne-Rhône-Alpes",
                ZipCode = "69001",
                Country = "France",
                Phone = "+33623456789",
                IsDefault = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new UserAddress
            {
                Id = Guid.NewGuid(),
                UserId = testUserId,
                Type = AddressType.Both,
                FirstName = "Pierre",
                LastName = "Bernard",
                Street = "789 Boulevard Victor Hugo",
                City = "Marseille",
                State = "Provence-Alpes-Côte d'Azur",
                ZipCode = "13001",
                Country = "France",
                Phone = "+33634567890",
                IsDefault = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new UserAddress
            {
                Id = Guid.NewGuid(),
                UserId = testUserId,
                Type = AddressType.Shipping,
                FirstName = "Sophie",
                LastName = "Dubois",
                Street = "321 Rue Nationale",
                City = "Toulouse",
                State = "Occitanie",
                ZipCode = "31000",
                Country = "France",
                Phone = "+33645678901",
                IsDefault = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };

        modelBuilder.Entity<UserAddress>().HasData(addresses);
    }
}
