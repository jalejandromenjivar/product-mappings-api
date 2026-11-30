using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProductMappings.Api;
using ProductMappings.Application;
using ProductMappings.Domain;
using ProductMappings.Infrastructure;

namespace ProductMappings.Tests;

public sealed class MappingServiceTests
{
    [Fact]
    public async Task CreateRejectsDuplicateMapping()
    {
        var mappings = new FakeMappingRepository();
        mappings.Mappings.Add(new ProductMapping
        {
            Id = 1,
            StoreId = "STORE-1",
            Provider = Provider.UberEats,
            ExternalItemId = "UE-1001",
            PosProductId = "P-100",
            CreatedAtUtc = DateTime.UtcNow
        });
        var service = new MappingService(mappings, new FakePosProductRepository());

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.CreateAsync(new CreateMappingRequest(
            " STORE-1 ", Provider.UberEats, " UE-1001 ", " P-100 ")));

        Assert.Equal("DUPLICATE_MAPPING", exception.ErrorCode);
        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task CreateRejectsInactivePosProduct()
    {
        var service = new MappingService(new FakeMappingRepository(), new FakePosProductRepository());

        var exception = await Assert.ThrowsAsync<ApiException>(() => service.CreateAsync(new CreateMappingRequest(
            "STORE-1", Provider.UberEats, "UE-OLD-9", "P-104")));

        Assert.Equal("POS_PRODUCT_INACTIVE", exception.ErrorCode);
        Assert.Equal(422, exception.StatusCode);
    }

    [Fact]
    public async Task CreateTrimsIdentifiersBeforeRepositoryCallsAndPersistence()
    {
        var mappings = new FakeMappingRepository();
        var service = new MappingService(mappings, new FakePosProductRepository());

        var result = await service.CreateAsync(new CreateMappingRequest(
            " TRIM-STORE ", Provider.DoorDash, " DD-TRIM-1 ", " P-100 "));

        Assert.Equal("TRIM-STORE", result.StoreId);
        Assert.Equal("DD-TRIM-1", result.ExternalItemId);
        Assert.Equal("P-100", result.PosProductId);
        Assert.Equal("TRIM-STORE", Assert.Single(mappings.Mappings).StoreId);
    }

    [Fact]
    public async Task CreateStoresUtcTimestamp()
    {
        var mappings = new FakeMappingRepository();
        var service = new MappingService(mappings, new FakePosProductRepository());

        var result = await service.CreateAsync(new CreateMappingRequest(
            "UTC-STORE", Provider.DoorDash, "DD-UTC-1", "P-100"));

        Assert.Equal(DateTimeKind.Utc, result.CreatedAtUtc.Kind);
        Assert.InRange(result.CreatedAtUtc, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetPagedRejectsInvalidPagination(int page, int pageSize)
    {
        var service = new MappingService(new FakeMappingRepository(), new FakePosProductRepository());

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GetPagedAsync(null, null, page, pageSize));

        Assert.Equal("VALIDATION_ERROR", exception.ErrorCode);
        Assert.Equal(400, exception.StatusCode);
    }

    [Theory]
    [InlineData("0")]
    [InlineData(" 0 ")]
    [InlineData("99")]
    public async Task GetPagedRejectsNumericProvider(string provider)
    {
        var service = new MappingService(new FakeMappingRepository(), new FakePosProductRepository());

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.GetPagedAsync(null, provider, 1, 20));

        Assert.Equal("VALIDATION_ERROR", exception.ErrorCode);
        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task UnhandledExceptionsReturnUniformInternalError()
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await new ApiExceptionHandler().TryHandleAsync(
            context, new InvalidOperationException(), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var document = await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("INTERNAL_ERROR", document.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal("An unexpected error occurred.", document.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ResolveRejectsEmptyExternalItemIds()
    {
        var service = new MappingService(new FakeMappingRepository(), new FakePosProductRepository());

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            service.ResolveAsync(new ResolveRequest("STORE-1", Provider.UberEats, [])));

        Assert.Equal("VALIDATION_ERROR", exception.ErrorCode);
        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task ResolveReturnsResolvedAndMissingItems()
    {
        var mappings = new FakeMappingRepository();
        mappings.Mappings.Add(new ProductMapping
        {
            Id = 1,
            StoreId = "STORE-1",
            Provider = Provider.UberEats,
            ExternalItemId = "UE-1001",
            PosProductId = "P-100",
            CreatedAtUtc = DateTime.UtcNow
        });
        mappings.Mappings.Add(new ProductMapping
        {
            Id = 2,
            StoreId = "STORE-1",
            Provider = Provider.UberEats,
            ExternalItemId = "UE-OLD-9",
            PosProductId = "P-104",
            CreatedAtUtc = DateTime.UtcNow
        });

        var service = new MappingService(mappings, new FakePosProductRepository());
        var result = await service.ResolveAsync(new ResolveRequest(
            "STORE-1", Provider.UberEats, ["UE-1001", "UE-2002", "UE-OLD-9"]));

        Assert.Single(result.Resolved);
        Assert.Equal("P-100", result.Resolved[0].PosProductId);
        Assert.Equal(2, result.Missing.Count);
        Assert.Contains(result.Missing, x => x.ExternalItemId == "UE-2002" && x.Reason == "NOT_MAPPED");
        Assert.Contains(result.Missing, x => x.ExternalItemId == "UE-OLD-9" && x.Reason == "POS_PRODUCT_INACTIVE");
    }

    private sealed class FakePosProductRepository : IPosProductRepository
    {
        private readonly Dictionary<string, PosProduct> _products = new()
        {
            ["P-100"] = new PosProduct { Id = "P-100", Name = "Hamburguesa clásica", Price = 6.50m, IsActive = true },
            ["P-104"] = new PosProduct { Id = "P-104", Name = "Ensalada de temporada", Price = 5.25m, IsActive = false }
        };

        public Task<PosProduct?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_products.GetValueOrDefault(id));
    }

    private sealed class FakeMappingRepository : IProductMappingRepository
    {
        public List<ProductMapping> Mappings { get; } = [];

        public Task<bool> ExistsAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Mappings.Any(x => x.StoreId == storeId && x.Provider == provider && x.ExternalItemId == externalItemId));

        public Task<ProductMapping?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Mappings.FirstOrDefault(x => x.Id == id));

        public Task<(IReadOnlyList<ProductMapping> Items, int Total)> GetPagedAsync(string? storeId, Provider? provider, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            var query = Mappings.AsEnumerable();
            if (storeId is not null) query = query.Where(x => x.StoreId == storeId);
            if (provider.HasValue) query = query.Where(x => x.Provider == provider.Value);
            var items = query.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return Task.FromResult<(IReadOnlyList<ProductMapping>, int)>((items, query.Count()));
        }

        public Task<ProductMapping?> FindAsync(string storeId, Provider provider, string externalItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Mappings.FirstOrDefault(x => x.StoreId == storeId && x.Provider == provider && x.ExternalItemId == externalItemId));

        public Task<bool> CreateAsync(ProductMapping mapping, CancellationToken cancellationToken = default)
        {
            if (Mappings.Any(x => x.StoreId == mapping.StoreId && x.Provider == mapping.Provider && x.ExternalItemId == mapping.ExternalItemId))
                return Task.FromResult(false);
            mapping.Id = Mappings.Count + 1;
            Mappings.Add(mapping);
            return Task.FromResult(true);
        }
    }
}

public sealed class ProductMappingsApiTests : IClassFixture<ProductMappingsWebApplicationFactory>
{
    private readonly ProductMappingsWebApplicationFactory _factory;

    public ProductMappingsApiTests(ProductMappingsWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task CreateMappingReturnsCreated()
    {
        var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/product-mappings", new
        {
            storeId = "TEST-STORE",
            provider = "UberEats",
            externalItemId = "UE-TEST-1",
            posProductId = "P-100"
        });

        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
    }

    [Theory]
    [InlineData("P-999", "POS_PRODUCT_NOT_FOUND")]
    [InlineData("P-104", "POS_PRODUCT_INACTIVE")]
    public async Task CreateReturnsDocumentedPosProductErrors(string posProductId, string expectedErrorCode)
    {
        var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/product-mappings", new
        {
            storeId = "ERROR-STORE",
            provider = "UberEats",
            externalItemId = $"UE-{expectedErrorCode}",
            posProductId
        });

        await AssertApiError(response, System.Net.HttpStatusCode.UnprocessableEntity, expectedErrorCode);
    }

    [Fact]
    public async Task DuplicateMappingReturnsDocumentedError()
    {
        var client = _factory.CreateClient();
        var request = new
        {
            storeId = "DUPLICATE-ERROR-STORE",
            provider = "DoorDash",
            externalItemId = "DD-DUPLICATE-ERROR",
            posProductId = "P-100"
        };

        using var firstResponse = await client.PostAsJsonAsync("/api/v1/product-mappings", request);
        Assert.Equal(System.Net.HttpStatusCode.Created, firstResponse.StatusCode);

        using var duplicateResponse = await client.PostAsJsonAsync("/api/v1/product-mappings", request);
        await AssertApiError(duplicateResponse, System.Net.HttpStatusCode.Conflict, "DUPLICATE_MAPPING");
    }

    [Fact]
    public async Task InvalidProviderReturnsDocumentedValidationError()
    {
        var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/product-mappings", new
        {
            storeId = "INVALID-PROVIDER-STORE",
            provider = 99,
            externalItemId = "UE-INVALID-PROVIDER",
            posProductId = "P-100"
        });

        await AssertApiError(response, System.Net.HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Theory]
    [InlineData("?page=0&pageSize=20")]
    [InlineData("?page=1&pageSize=0")]
    public async Task ListRejectsExplicitZeroPagination(string query)
    {
        var client = _factory.CreateClient();
        using var response = await client.GetAsync($"/api/v1/product-mappings{query}");

        await AssertApiError(response, System.Net.HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("99")]
    public async Task ListRejectsNumericProvider(string provider)
    {
        var client = _factory.CreateClient();
        using var response = await client.GetAsync($"/api/v1/product-mappings?provider={provider}");

        await AssertApiError(response, System.Net.HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task GetMissingMappingReturnsJsonNotFound()
    {
        var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/product-mappings/999");

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("MAPPING_NOT_FOUND", document.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal("El id no existe", document.RootElement.GetProperty("message").GetString());
    }

    private static async Task AssertApiError(HttpResponseMessage response, System.Net.HttpStatusCode expectedStatus, string expectedErrorCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedErrorCode, document.RootElement.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task AllFourEndpointsWorkTogether()
    {
        var client = _factory.CreateClient();
        var jsonOptions = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        const string storeId = "STORE-API-ALL";
        const string externalItemId = "UE-API-ALL";

        using var createResponse = await client.PostAsJsonAsync("/api/v1/product-mappings", new
        {
            storeId,
            provider = "UberEats",
            externalItemId,
            posProductId = "P-100"
        });

        Assert.Equal(System.Net.HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<MappingResponse>(jsonOptions);
        Assert.NotNull(created);
        Assert.Equal(storeId, created.StoreId);

        using var getResponse = await client.GetAsync($"/api/v1/product-mappings/{created.Id}");
        Assert.Equal(System.Net.HttpStatusCode.OK, getResponse.StatusCode);
        var getContent = await getResponse.Content.ReadAsStringAsync();
        using var fetchedDocument = System.Text.Json.JsonDocument.Parse(getContent);
        Assert.EndsWith("Z", fetchedDocument.RootElement.GetProperty("createdAtUtc").GetString());
        var fetched = System.Text.Json.JsonSerializer.Deserialize<MappingResponse>(getContent, jsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);

        using var listResponse = await client.GetAsync($"/api/v1/product-mappings?storeId={storeId}&provider=UberEats");
        Assert.Equal(System.Net.HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<MappingListResponse>(jsonOptions);
        Assert.NotNull(list);
        Assert.Equal(1, list.Total);
        Assert.Single(list.Items);

        using var resolveResponse = await client.PostAsJsonAsync("/api/v1/product-mappings/resolve", new
        {
            storeId,
            provider = "UberEats",
            externalItemIds = new[] { externalItemId }
        });
        Assert.Equal(System.Net.HttpStatusCode.OK, resolveResponse.StatusCode);
        var resolved = await resolveResponse.Content.ReadFromJsonAsync<ResolveResponse>(jsonOptions);
        Assert.NotNull(resolved);
        Assert.Single(resolved.Resolved);
        Assert.Equal("P-100", resolved.Resolved[0].PosProductId);
    }
}

public sealed class ProductMappingsWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<MappingsDbContext>>();
            services.RemoveAll<MappingsDbContext>();

            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            services.AddSingleton(connection);
            services.AddDbContext<MappingsDbContext>(options => options.UseSqlite(connection));
        });
    }
}
