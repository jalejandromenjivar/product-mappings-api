namespace ProductMappings.Domain;

public sealed class ProductMapping
{
    public int Id { get; set; }
    public required string StoreId { get; init; }
    public Provider Provider { get; init; }
    public required string ExternalItemId { get; init; }
    public required string PosProductId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}
