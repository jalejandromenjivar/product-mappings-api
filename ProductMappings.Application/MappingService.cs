using ProductMappings.Domain;

namespace ProductMappings.Application;

public sealed class MappingService(IProductMappingRepository mappings, IPosProductRepository posProducts)
{
    public async Task<MappingResponse> CreateAsync(CreateMappingRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.StoreId)) throw ApiExceptions.Validation("storeId is required.");
        if (request.Provider is null || !Enum.IsDefined(request.Provider.Value)) throw ApiExceptions.Validation("provider is required and must be UberEats, DoorDash or Grubhub.");
        if (string.IsNullOrWhiteSpace(request.ExternalItemId)) throw ApiExceptions.Validation("externalItemId is required.");
        if (request.ExternalItemId.Length > 100) throw ApiExceptions.Validation("externalItemId has a maximum of 100 characters.");
        if (string.IsNullOrWhiteSpace(request.PosProductId)) throw ApiExceptions.Validation("posProductId is required.");

        var posProduct = await posProducts.GetByIdAsync(request.PosProductId, cancellationToken);
        if (posProduct is null) throw ApiExceptions.PosProductNotFound();
        if (!posProduct.IsActive) throw ApiExceptions.PosProductInactive();

        if (await mappings.ExistsAsync(request.StoreId, request.Provider.Value, request.ExternalItemId, cancellationToken))
            throw ApiExceptions.DuplicateMapping();

        var mapping = new ProductMapping
        {
            StoreId = request.StoreId.Trim(),
            Provider = request.Provider.Value,
            ExternalItemId = request.ExternalItemId.Trim(),
            PosProductId = request.PosProductId.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        if (!await mappings.CreateAsync(mapping, cancellationToken))
            throw ApiExceptions.DuplicateMapping();

        return ToResponse(mapping);
    }

    public async Task<MappingResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var mapping = await mappings.GetByIdAsync(id, cancellationToken);
        return mapping is null ? null : ToResponse(mapping);
    }

    public async Task<MappingListResponse> GetPagedAsync(string? storeId, Provider? provider, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) throw ApiExceptions.Validation("page must be at least 1.");
        if (pageSize < 1 || pageSize > 100) throw ApiExceptions.Validation("pageSize must be between 1 and 100.");

        var result = await mappings.GetPagedAsync(storeId, provider, page, pageSize, cancellationToken);
        return new MappingListResponse(result.Items.Select(ToResponse).ToArray(), result.Total);
    }

    public async Task<ResolveResponse> ResolveAsync(ResolveRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.StoreId)) throw ApiExceptions.Validation("storeId is required.");
        if (request.Provider is null || !Enum.IsDefined(request.Provider.Value)) throw ApiExceptions.Validation("provider is required and must be UberEats, DoorDash or Grubhub.");
        if (request.ExternalItemIds is null || request.ExternalItemIds.Length == 0)
            throw ApiExceptions.Validation("externalItemIds must contain at least one item.");

        var resolved = new List<ResolvedItem>();
        var missing = new List<MissingItem>();

        foreach (var externalItemId in request.ExternalItemIds.Distinct(StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(externalItemId)) continue;

            var mapping = await mappings.FindAsync(request.StoreId.Trim(), request.Provider.Value, externalItemId.Trim(), cancellationToken);
            if (mapping is null)
            {
                missing.Add(new MissingItem(externalItemId, "NOT_MAPPED"));
                continue;
            }

            var posProduct = await posProducts.GetByIdAsync(mapping.PosProductId, cancellationToken);
            if (posProduct is null)
            {
                missing.Add(new MissingItem(externalItemId, "NOT_MAPPED"));
            }
            else if (!posProduct.IsActive)
            {
                missing.Add(new MissingItem(externalItemId, "POS_PRODUCT_INACTIVE"));
            }
            else
            {
                resolved.Add(new ResolvedItem(externalItemId, posProduct.Id, posProduct.Name, posProduct.Price));
            }
        }

        return new ResolveResponse(resolved, missing);
    }

    private static MappingResponse ToResponse(ProductMapping mapping) =>
        new(mapping.Id, mapping.StoreId, mapping.Provider, mapping.ExternalItemId, mapping.PosProductId, mapping.CreatedAtUtc);
}
