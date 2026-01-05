using Config.Service.Models;
using BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Config.Service.Data;

public class ConfigDbContext : BaseDbContext
{
    public ConfigDbContext(DbContextOptions<ConfigDbContext> options) : base(options) { }

    public DbSet<TenantConfiguration> TenantConfigurations { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TenantConfiguration>(entity =>
        {
            entity.HasIndex(e => e.TenantId).IsUnique();
            entity.HasIndex(e => e.Domain).IsUnique();
            entity.Property(e => e.Settings).HasColumnType("jsonb");
        });
    }
}
