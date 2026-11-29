using Microsoft.EntityFrameworkCore;
using ProductMappings.Application;
using ProductMappings.Domain;

namespace ProductMappings.Infrastructure;

public sealed class PosProductRepository(MappingsDbContext db) : IPosProductRepository
{
    public Task<PosProduct?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        db.PosProducts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
}

public sealed class ProductMappingRepository(MappingsDbContext db) : IProductMappingRepository
{
    public Task<bool> ExistsAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default) =>
        db.ProductMappings.AsNoTracking().AnyAsync(x =>
            x.StoreId == storeId && x.Provider == provider && x.ExternalItemId == externalItemId, cancellationToken);

    public Task<ProductMapping?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.ProductMappings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<ProductMapping> Items, int Total)> GetPagedAsync(string? storeId, Provider? provider, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = db.ProductMappings.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(storeId)) query = query.Where(x => x.StoreId == storeId);
        if (provider.HasValue) query = query.Where(x => x.Provider == provider.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<ProductMapping?> FindAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default) =>
        db.ProductMappings.AsNoTracking().FirstOrDefaultAsync(x =>
            x.StoreId == storeId && x.Provider == provider && x.ExternalItemId == externalItemId, cancellationToken);

    public async Task<bool> CreateAsync(ProductMapping mapping, CancellationToken cancellationToken = default)
    {
        db.ProductMappings.Add(mapping);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            db.Entry(mapping).State = EntityState.Detached;
            return false;
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase) == true;
}
