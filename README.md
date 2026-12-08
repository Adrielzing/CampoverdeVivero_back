# Campoverde Backend

.NET 10 (Clean Architecture), PostgreSQL y MongoDB.

Capas: `Api` → `Application` y `Infrastructure`; `Infrastructure` → `Application` y `Domain`; `Application` → `Domain`.

```bash
dotnet user-secrets set JwtSettings:SecretKey "$(openssl rand -base64 48)" --project Campoverde.Api
dotnet user-secrets set ConnectionStrings:DefaultConnection "Host=localhost;Port=5432;Database=campoverde_db;Username=postgres;Password=<clave>" --project Campoverde.Api
dotnet user-secrets set Seed:DefaultPassword "<clave de los usuarios de ejemplo>" --project Campoverde.Api
dotnet run --project Campoverde.Api   # http://localhost:5252/scalar/v1
dotnet test Campoverde.slnx
```

El esquema se crea con migraciones (ver [`database/README.md`](database/README.md)). En Development se aplican al arrancar.
Las pruebas necesitan Docker.

Usuarios de ejemplo (solo Development, con la clave de `Seed:DefaultPassword`): `admin@campoverde.test`,
`catalogo@campoverde.test` y `ventas@campoverde.test`.

- **Roles:** `Admin` (todo), `CatalogEditor` (plantas, fotos y stock), `Sales` (pedidos y venta en el local).
- **Idempotencia:** los `POST` que crean pedidos o mueven stock exigen la cabecera `Idempotency-Key`.
- **Pedidos:** Nuevo → Confirmado (descuenta stock) → Pagado → Entregado; cancelar devuelve el stock.
  Límite público de `OrderThrottling:MaxPerIpPerMinute` pedidos por IP (10 por defecto).
- **Eventos de la tienda:** `store_events` en MongoDB, anónimos y borrados a los 90 días.
- Los datos de ejemplo usan un WhatsApp inventado: cámbialo en `/admin/settings` antes de publicar.
- **Logs:** consola y `logs/`, con `TraceId` (también en la cabecera `X-Trace-Id`) para seguir cada petición.
- **Auditoría:** colecciones `audit_log` y `security_events` de MongoDB. Si MongoDB no está, la API sigue.
- **Fotos:** carpeta `storage/`, servidas en `/files`. Respáldala junto con la base de datos.
- En producción define `ADMIN_EMAIL`, `ADMIN_PASSWORD` y `Cors:AllowedOrigins`.
- Detrás de un servidor web o proxy define `ForwardedHeaders:KnownNetworks` (o `KnownProxies`) con su dirección.
  Sin esto, todos los clientes comparten la IP del proxy: el bloqueo de ingreso afecta a todos y los logs no sirven.

Con Docker: copia `.env.example` como `.env`, completa los valores y ejecuta `docker compose up --build`.
