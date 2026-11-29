namespace ProductMappings.Application;

public sealed class ApiException(string errorCode, string message, int statusCode) : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
    public int StatusCode { get; } = statusCode;
}

public static class ApiExceptions
{
    public static ApiException Validation(string message) =>
        new("VALIDATION_ERROR", message, 400);

    public static ApiException MappingNotFound() =>
        new("MAPPING_NOT_FOUND", "The product mapping was not found.", 404);

    public static ApiException DuplicateMapping() =>
        new("DUPLICATE_MAPPING", "A mapping already exists for this store, provider and external item.", 409);

    public static ApiException PosProductNotFound() =>
        new("POS_PRODUCT_NOT_FOUND", "The POS product was not found.", 422);

    public static ApiException PosProductInactive() =>
        new("POS_PRODUCT_INACTIVE", "The POS product is inactive.", 422);
}
