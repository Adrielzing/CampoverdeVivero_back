# Campoverde Backend

.NET 10 (Clean Architecture), PostgreSQL y MongoDB.

Capas: `Api` → `Application` y `Infrastructure`; `Infrastructure` → `Application` y `Domain`; `Application` → `Domain`.

```bash
dotnet user-secrets set JwtSettings:SecretKey "$(openssl rand -base64 48)" --project Campoverde.Api
dotnet run --project Campoverde.Api   # http://localhost:5252/scalar/v1
dotnet test Campoverde.slnx
```

Con Docker: copia `.env.example` como `.env`, completa los valores y ejecuta `docker compose up --build`.
