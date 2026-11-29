using ProductMappings.Domain;

namespace ProductMappings.Application;

public sealed record CreateMappingRequest(string? StoreId, Provider? Provider, string? ExternalItemId, string? PosProductId);

public sealed record MappingResponse(int Id, string StoreId, Provider Provider, string ExternalItemId, string PosProductId, DateTime CreatedAtUtc);

public sealed record ResolveRequest(string? StoreId, Provider? Provider, string[]? ExternalItemIds);

public sealed record ResolvedItem(string ExternalItemId, string PosProductId, string Name, decimal Price);

public sealed record MissingItem(string ExternalItemId, string Reason);

public sealed record ResolveResponse(IReadOnlyList<ResolvedItem> Resolved, IReadOnlyList<MissingItem> Missing);

public sealed record MappingListResponse(IReadOnlyList<MappingResponse> Items, int Total);
