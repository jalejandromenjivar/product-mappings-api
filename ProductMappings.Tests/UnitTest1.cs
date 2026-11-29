using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
            "STORE-1", Provider.UberEats, "UE-1001", "P-100")));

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
