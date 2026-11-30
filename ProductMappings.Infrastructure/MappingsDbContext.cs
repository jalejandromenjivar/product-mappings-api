using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ProductMappings.Domain;

namespace ProductMappings.Infrastructure;

public sealed class MappingsDbContext(DbContextOptions<MappingsDbContext> options) : DbContext(options)
{
    public DbSet<PosProduct> PosProducts => Set<PosProduct>();
    public DbSet<ProductMapping> ProductMappings => Set<ProductMapping>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var posProduct = modelBuilder.Entity<PosProduct>();
        posProduct.ToTable("PosProducts");
        posProduct.HasKey(x => x.Id);
        posProduct.Property(x => x.Id).HasMaxLength(100);
        posProduct.Property(x => x.Name).HasMaxLength(200).IsRequired();
        posProduct.Property(x => x.Price).HasPrecision(10, 2);

        posProduct.HasData(
            new PosProduct { Id = "P-100", Name = "Hamburguesa clásica", Price = 6.50m, IsActive = true },
            new PosProduct { Id = "P-101", Name = "Papas medianas", Price = 2.75m, IsActive = true },
            new PosProduct { Id = "P-102", Name = "Refresco mediano", Price = 1.95m, IsActive = true },
            new PosProduct { Id = "P-103", Name = "Combo familiar", Price = 18.00m, IsActive = true },
            new PosProduct { Id = "P-104", Name = "Ensalada de temporada", Price = 5.25m, IsActive = false });

        var mapping = modelBuilder.Entity<ProductMapping>();
        mapping.ToTable("ProductMappings");
        mapping.HasKey(x => x.Id);
        mapping.Property(x => x.StoreId).HasMaxLength(100).IsRequired();
        mapping.Property(x => x.ExternalItemId).HasMaxLength(100).IsRequired();
        mapping.Property(x => x.PosProductId).HasMaxLength(100).IsRequired();
        mapping.Property(x => x.Provider).HasConversion<string>().HasMaxLength(20).IsRequired();
        mapping.Property(x => x.CreatedAtUtc)
            .HasConversion(new ValueConverter<DateTime, DateTime>(
                value => value,
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc)))
            .IsRequired();
        mapping.HasIndex(x => new { x.StoreId, x.Provider, x.ExternalItemId }).IsUnique();

        mapping.HasData(new
        {
            Id = 1,
            StoreId = "STORE-1",
            Provider = Provider.UberEats,
            ExternalItemId = "UE-OLD-9",
            PosProductId = "P-104",
            CreatedAtUtc = new DateTime(2026, 11, 25, 15, 4, 5, DateTimeKind.Utc)
        });
    }
}
