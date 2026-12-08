using Campoverde.Application.Common.Constants;

namespace Campoverde.Infrastructure.Persistence.MongoDb;

public class MongoDbOptions
{
    public const string SectionName = ConfigurationConstants.MongoDbSettings.SectionName;

    public string ConnectionString { get; set; } = string.Empty;

    public string DatabaseName { get; set; } = "campoverde_nosql_db";
}
