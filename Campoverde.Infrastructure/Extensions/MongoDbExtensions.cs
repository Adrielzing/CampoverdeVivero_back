using Campoverde.Application.Common.Constants;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Infrastructure.Persistence.MongoDb;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Campoverde.Infrastructure.Extensions;

public static class MongoDbExtensions
{
    public static IServiceCollection AddMongoDb(this IServiceCollection services, IConfiguration configuration)
    {
        var options = new MongoDbOptions();
        configuration.GetSection(MongoDbOptions.SectionName).Bind(options);

        var connectionString = configuration.GetConnectionString(ConfigurationConstants.ConnectionStrings.MongoDbConnection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = options.ConnectionString;
        }

        // MongoDB es opcional: sin cadena de conexión no se registra.
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddSingleton<IAuditSink, NullAuditSink>();
            services.AddSingleton<IStoreEventSink, NullStoreEventSink>();
            return services;
        }

        RegisterMappings();

        services.AddSingleton<IMongoClient>(new MongoClient(connectionString));
        services.AddScoped<IMongoDatabase>(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName));
        services.AddScoped<IMongoDbContext>(sp => new MongoDbContext(sp.GetRequiredService<IMongoClient>(), options.DatabaseName));

        services.AddSingleton<IAuditSink>(sp => new MongoAuditSink(sp.GetRequiredService<IMongoClient>(), options.DatabaseName));
        services.AddSingleton<IStoreEventSink>(sp => new MongoStoreEventSink(sp.GetRequiredService<IMongoClient>(), options.DatabaseName));

        return services;
    }

    private static void RegisterMappings()
    {
        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
        BsonSerializer.TryRegisterSerializer(new DecimalSerializer(BsonType.Decimal128));
        BsonSerializer.TryRegisterSerializer(new DateTimeOffsetSerializer(BsonType.DateTime));

        ConventionRegistry.Register(
            "CampoverdeConventions",
            new ConventionPack
            {
                new CamelCaseElementNameConvention(),
                new IgnoreExtraElementsConvention(true),
                new IgnoreIfNullConvention(true),
                new EnumRepresentationConvention(BsonType.String)
            },
            type => type.Namespace?.StartsWith("Campoverde.") == true);
    }
}
