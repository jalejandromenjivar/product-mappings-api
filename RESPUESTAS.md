# Parte 2: Mantenimiento

## Revisión del endpoint

1. **SQL injection y operaciones síncronas:** `PosProductId` se concatena en `FromSqlRaw`; un valor malicioso podría alterar o consultar datos. Se corrige usando LINQ sobre entidades o consultas parametrizadas, como `GetByIdAsync` en `PosProductRepository`. Además, el handler es `async` pero ejecuta `.FirstOrDefault()`, `.Any()` y `.SaveChanges()` de forma síncrona; debe usar sus equivalentes asíncronos para evitar bloquear hilos.
2. **Regla 6 no garantizada:** comprobar duplicados y guardar no es una operación única; dos solicitudes pueden pasar ambos. Se corrige con un índice único compuesto y `DbUpdateException` traducido a 409, como en `MappingsDbContext` y `ProductMappingRepository`.
3. **Respuestas incorrectas y datos ocultos:** devuelve 200 para producto inexistente y captura todas las excepciones devolviendo 200 vacío. Se usan 422/404/409/400 explícitos y un `IExceptionHandler` con formato uniforme en `ApiExceptionHandler.cs`.
4. **Duplicado global:** `Any` solo usa `ExternalItemId`, ignorando tienda y plataforma. El índice único usa `StoreId + Provider + ExternalItemId`.
5. **Fecha local:** `DateTime.Now` puede producir una hora que no sea UTC. Se guarda `DateTime.UtcNow`.
6. **Validaciones incompletas:** no valida campos obligatorios, longitud ni enum. Se validan en `MappingService` y al enlazar JSON.
7. **Transacción/estado:** `SaveChanges` no valida producto activo ni puede recuperar un 409 consistente. Los registros POS se leen y se valida su estado antes de crear el mapeo.

La implementación ya resuelve lo anterior principalmente en `MappingsDbContext.cs`, `MappingService.cs`, `Repositories.cs`, `ApiExceptionHandler.cs` y `Program.cs`.

## Bug reportado

Primero revisaría el log de `resolve` correlacionando tienda, plataforma y hora exacta con las filas visibles del portal. Después comprobaría los filtros de consulta por `STORE-7`, `UberEats` y el `externalItemId`, la ausencia de un mapeo real en la base de datos de producción y la condición activa del producto POS.

Causas posibles: diferencia de mayúsculas o espacios en el código externo; consultaría si el portal guarda el valor exacto y lo compararía byte a byte. Una plataforma o tienda incorrecta; revisaría los valores de `StoreId` y `Provider` junto al request. Un cambio reciente de `externalItemId` en el menú de Uber Eats el lunes o un desfase de caché/réplica entre el portal y la API; contrastaría los identificadores y las marcas de tiempo en ambas fuentes. En cada caso usaría logs y una consulta directa a la base de datos para confirmar o descartar.

Lo corregiría normalizando solo espacios y conservando el identificador original, y agregaría validaciones e índices que hagan visibles inconsistencias. Evitaría recurrencias con pruebas de integración para cada combinación tienda/plataforma, métricas de códigos `NOT_MAPPED`, y alertas sobre diferencias entre lo creado y lo resuelto.

# Parte 3: Preguntas cortas

1. **Referencias:** Domain no referencia a nadie y contiene entidades y enums; Application referencia Domain y define casos de uso; Infrastructure referencia Application/Domain para EF Core y repositorios; Api referencia Application/Infrastructure para composición. Si Domain referenciara EF Core, la capa de negocio dependería de SQL Server/SQLite y perdería independencia, dificultando pruebas y cambios de persistencia.

2. **Existencia y estado:** se valida en `MappingService`, antes de guardar, consultando `IPosProductRepository`. Es una regla de negocio y necesita datos compartidos, por lo que no pertenece al controlador. En cambio, `externalItemId` obligatorio y su longitud son validaciones de forma de la entrada; se pueden validar antes de consultar datos y corresponden a `VALIDATION_ERROR`.

3. **Ejemplos HTTP:** 400 por falta de `externalItemId` o longitud mayor a 100; 404 al pedir un id inexistente; 409 al repetir `STORE-1`/`UberEats`/`UE-1001`; 422 al usar un `P-104` inactivo o un POS que no existe. El duplicado es 409 porque el recurso ya existe y el conflicto impide crear otro; 400 describe una petición mal formada, no un recurso válido que se repite.

4. **Nueva columna obligatoria:** añadiría `externalItemName` nullable al modelo y migración, desplegaría la nueva versión sin detener la API y rellenaría los existentes desde datos conocidos o con un fallback seguro. Haría la columna no nullable solo en una migración posterior, manteniendo compatibilidad temporal con clientes. También versionaría el contrato si cambia el payload y escribiría pruebas sobre migración y datos existentes.

5. **Webhook repetido:** usaría una clave de idempotencia basada en el identificador externo entregado por la plataforma y una tabla de solicitudes procesadas con índice único. El primer webhook crea la orden y guarda la clave dentro de la misma transacción; los reenvíos devuelven el resultado previo o se reconocen sin crear otra fila.

6. **Configuración y secretos:** usaría `appsettings.Development.json` o variables de entorno para desarrollo, secretos de usuario o contenedores para pruebas locales y un proveedor seguro como Azure Key Vault o secretos del hosting en producción. El repositorio nunca debe contener cadenas reales, claves privadas, tokens, certificados ni archivos de secretos; solo nombres de configuración y plantillas sin valores sensibles.
