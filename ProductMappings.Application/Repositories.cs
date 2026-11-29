using ProductMappings.Domain;

namespace ProductMappings.Application;

public interface IPosProductRepository
{
    Task<PosProduct?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
}

public interface IProductMappingRepository
{
    Task<bool> ExistsAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default);
    Task<ProductMapping?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<ProductMapping> Items, int Total)> GetPagedAsync(string? storeId, Provider? provider, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ProductMapping?> FindAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default);
    Task<bool> CreateAsync(ProductMapping mapping, CancellationToken cancellationToken = default);
}
