namespace Linguibuddy.Helpers;

public enum DatabaseProvider
{
    Sqlite = 0,
    PostgreSql = 1,
    ObjectDb = 2,
    MongoDb = 3
}

public static class DatabaseProviderNames
{
    public static string DisplayName(DatabaseProvider provider) => provider switch
    {
        DatabaseProvider.Sqlite => "SQLite (relational)",
        DatabaseProvider.PostgreSql => "PostgreSQL (object-relational)",
        DatabaseProvider.ObjectDb => "BTDB ObjectDB (object)",
        DatabaseProvider.MongoDb => "MongoDB (NoSQL)",
        _ => provider.ToString()
    };
}
