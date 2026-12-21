using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Linguibuddy.Data;

public class DatabaseSettings
{
    public string PostgreSql { get; init; } =
        "Host=127.0.0.1;Port=5432;Database=linguibuddy;Username=linguibuddy;Password=linguibuddy";

    public string MongoDb { get; init; } = "mongodb://127.0.0.1:27017";

    public string MongoDatabase { get; init; } = "linguibuddy";

    public static DatabaseSettings Load()
    {
        var settings = new DatabaseSettings();
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream("Linguibuddy.database.settings.json");
            if (stream != null)
            {
                using var reader = new StreamReader(stream);
                var json = JObject.Parse(reader.ReadToEnd());
                settings = new DatabaseSettings
                {
                    PostgreSql = json["PostgreSql"]?.ToString() ?? settings.PostgreSql,
                    MongoDb = json["MongoDb"]?.ToString() ?? settings.MongoDb,
                    MongoDatabase = json["MongoDatabase"]?.ToString() ?? settings.MongoDatabase
                };
            }
        }
        catch
        {
            // Defaults are enough for a local desktop run.
        }

        return new DatabaseSettings
        {
            PostgreSql = Environment.GetEnvironmentVariable("LINGUIBUDDY_POSTGRES") ?? settings.PostgreSql,
            MongoDb = Environment.GetEnvironmentVariable("LINGUIBUDDY_MONGO") ?? settings.MongoDb,
            MongoDatabase = Environment.GetEnvironmentVariable("LINGUIBUDDY_MONGO_DATABASE") ?? settings.MongoDatabase
        };
    }
}
