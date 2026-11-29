namespace ProductMappings.Domain;

public sealed class PosProduct
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public decimal Price { get; init; }
    public bool IsActive { get; init; }
}
