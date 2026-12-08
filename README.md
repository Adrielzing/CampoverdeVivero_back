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

Con Docker: copia `.env.example` como `.env`, completa los valores y ejecuta `docker compose up --build`.
