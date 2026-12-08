# Base de datos

El esquema se crea con migraciones de EF Core (`Campoverde.Infrastructure/Persistence/Migrations`).

```bash
dotnet tool restore
dotnet ef migrations add <Nombre> -p Campoverde.Infrastructure -s Campoverde.Api -o Persistence/Migrations
dotnet ef database update -p Campoverde.Infrastructure -s Campoverde.Api   # producción
```

En Development la API aplica las migraciones al arrancar.
