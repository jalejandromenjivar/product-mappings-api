using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using ProductMappings.Api;
using ProductMappings.Application;
using ProductMappings.Domain;
using ProductMappings.Infrastructure;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
});

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

var connectionString = builder.Configuration.GetConnectionString("MappingsDatabase")
    ?? "Data Source=productmappings.db";
builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();
app.UseExceptionHandler();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MappingsDbContext>();
    db.Database.Migrate();
}

var api = app.MapGroup("/api/v1/product-mappings");

api.MapPost("", async (CreateMappingRequest request, MappingService service, CancellationToken cancellationToken) =>
{
    var mapping = await service.CreateAsync(request, cancellationToken);
    return Results.Created($"/api/v1/product-mappings/{mapping.Id}", mapping);
});

api.MapGet("/{id:int}", async (int id, MappingService service, CancellationToken cancellationToken) =>
{
    var mapping = await service.GetByIdAsync(id, cancellationToken);
    return mapping is null
        ? Results.NotFound(new ApiErrorResponse("MAPPING_NOT_FOUND", "El id no existe"))
        : Results.Ok(mapping);
});

api.MapGet("", async (string? storeId, string? provider, MappingService service, CancellationToken cancellationToken, int page = 1, int pageSize = 20) =>
{
    Provider? parsedProvider = null;
    if (!string.IsNullOrWhiteSpace(provider))
    {
        if (!Enum.TryParse<Provider>(provider, false, out var value) || !Enum.IsDefined(value))
            throw ApiExceptions.Validation("provider must be UberEats, DoorDash or Grubhub.");
        parsedProvider = value;
    }

    var mappings = await service.GetPagedAsync(storeId, parsedProvider, page, pageSize, cancellationToken);
    return Results.Ok(mappings);
});

api.MapPost("/resolve", async (ResolveRequest request, MappingService service, CancellationToken cancellationToken) =>
{
    var result = await service.ResolveAsync(request, cancellationToken);
    return Results.Ok(result);
});

app.Run();

public partial class Program;
