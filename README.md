# Product Mappings API

API .NET 10 que crea y consulta mapeos entre códigos de plataformas de delivery y productos POS, y resuelve los códigos de una orden.

## Ejecutar

```powershell
cd C:\Users\jalej\source\repos\ProductMappings
dotnet build ProductMappings.slnx
dotnet run --project ProductMappings.Api
```

La API usa SQLite. Al iniciar aplica las migraciones y crea los datos iniciales en `productmappings.db`, ubicado en el directorio de ejecución. La URL HTTP predeterminada está en `Properties/launchSettings.json`.

Ejemplos de todos los endpoints están en `ProductMappings.Api/ProductMappings.Api.http`.

## Probar

```powershell
dotnet test ProductMappings.slnx
```

Las pruebas unitarias cubren duplicados, producto POS inactivo y resolución. También existe una prueba de integración con `WebApplicationFactory` sobre SQLite.

## Arquitectura y decisiones

- **Domain:** entidades `PosProduct`, `ProductMapping` y enum `Provider`.
- **Application:** casos de uso, repositorios abstractos, DTOs y excepciones de negocio.
- **Infrastructure:** EF Core SQLite, repositorios, migraciones y datos iniciales.
- **Api:** Minimal API, serialización camelCase/enum textual y formato uniforme de errores.
- **Tests:** xUnit y `WebApplicationFactory`.

La unicidad se impone con un índice compuesto y la aplicación también traduce violaciones concurrentes de SQLite a `409 DUPLICATE_MAPPING`. La regla de producto POS activo se ejecuta en el servicio de aplicación. Se usa `DateTime.UtcNow` y fechas UTC persistidas.

Supuestos: no se requieren autenticación ni datos externos; los precios son decimales USD; `pageSize` se limita a 100 aunque el valor predeterminado sea 20; los identificadores de entrada se conservan sin normalización salvo recorte de espacios alrededor.

## Mejoras con más tiempo

Se agregarían auditoría, cancelación completa, correlación estructurada, PUT/DELETE, prueba paralela real de concurrencia, Docker/compose, caché de lecturas y CI.

## Herramientas de IA

Se usó GitHub Copilot como asistente para interpretar el PDF, generar la estructura Clean Architecture, escribir EF Core/Minimal APIs, crear pruebas y redactar documentación. La implementación y las respuestas se verificaron compilando y ejecutando `dotnet build` y `dotnet test`.
