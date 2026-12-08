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

- **Roles:** `Admin` (todo), `CatalogEditor` (plantas, fotos y stock), `Sales` (ventas, próxima etapa).
- **Idempotencia:** los `POST` que crean o mueven stock exigen la cabecera `Idempotency-Key`.
- **Logs:** consola y `logs/`, con `TraceId` (también en la cabecera `X-Trace-Id`) para seguir cada petición.
- **Auditoría:** colecciones `audit_log` y `security_events` de MongoDB. Si MongoDB no está, la API sigue.
- **Fotos:** carpeta `storage/`, servidas en `/files`. Respáldala junto con la base de datos.
- En producción define `ADMIN_EMAIL`, `ADMIN_PASSWORD` y `Cors:AllowedOrigins`.
- Detrás de un servidor web o proxy define `ForwardedHeaders:KnownNetworks` (o `KnownProxies`) con su dirección.
  Sin esto, todos los clientes comparten la IP del proxy: el bloqueo de ingreso afecta a todos y los logs no sirven.

Con Docker: copia `.env.example` como `.env`, completa los valores y ejecuta `docker compose up --build`.
