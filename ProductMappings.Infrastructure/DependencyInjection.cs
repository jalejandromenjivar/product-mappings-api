using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductMappings.Application;

namespace ProductMappings.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<MappingsDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IPosProductRepository, PosProductRepository>();
        services.AddScoped<IProductMappingRepository, ProductMappingRepository>();
        services.AddScoped<MappingService>();
        return services;
    }
}
