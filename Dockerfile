FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY ["Campoverde.Domain/Campoverde.Domain.csproj", "Campoverde.Domain/"]
COPY ["Campoverde.Application/Campoverde.Application.csproj", "Campoverde.Application/"]
COPY ["Campoverde.Infrastructure/Campoverde.Infrastructure.csproj", "Campoverde.Infrastructure/"]
COPY ["Campoverde.Api/Campoverde.Api.csproj", "Campoverde.Api/"]
RUN dotnet restore "Campoverde.Api/Campoverde.Api.csproj"

COPY . .
RUN dotnet publish "Campoverde.Api/Campoverde.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish .
# La API escribe logs y fotos con un usuario sin privilegios.
RUN mkdir -p /app/logs /app/storage && chown app:app /app/logs /app/storage
USER app
ENTRYPOINT ["dotnet", "Campoverde.Api.dll"]
