using Linguibuddy.Helpers;
using Linguibuddy.Interfaces;

namespace Linguibuddy.Services;

public class DatabaseSelection : IDatabaseSelection
{
    private readonly string _path;

    public DatabaseSelection(string storageDirectory, DatabaseProvider active, string? startupWarning)
    {
        _path = Path.Combine(storageDirectory, "database-provider.txt");
        Active = active;
        Selected = Read(storageDirectory);
        StartupWarning = startupWarning;
    }

    public DatabaseProvider Selected { get; private set; }
    public DatabaseProvider Active { get; }
    public string? StartupWarning { get; }

    public IReadOnlyList<DatabaseProvider> Available { get; } =
    [
        DatabaseProvider.Sqlite,
        DatabaseProvider.PostgreSql,
        DatabaseProvider.ObjectDb,
        DatabaseProvider.MongoDb
    ];

    public void Select(DatabaseProvider provider)
    {
        Selected = provider;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, ((int)provider).ToString());
        try
        {
            Preferences.Default.Set(Constants.DatabaseProviderKey, (int)provider);
        }
        catch
        {
            // The file is the source of truth for the next startup.
        }
    }

    public static DatabaseProvider Read(string storageDirectory)
    {
        try
        {
            var path = Path.Combine(storageDirectory, "database-provider.txt");
            if (File.Exists(path) && int.TryParse(File.ReadAllText(path), out var stored) &&
                Enum.IsDefined(typeof(DatabaseProvider), stored))
                return (DatabaseProvider)stored;
        }
        catch
        {
            // Fall through to preferences.
        }

        try
        {
            var preferred = Preferences.Default.Get(Constants.DatabaseProviderKey, (int)DatabaseProvider.Sqlite);
            if (Enum.IsDefined(typeof(DatabaseProvider), preferred))
                return (DatabaseProvider)preferred;
        }
        catch
        {
            // MAUI preferences are unavailable in some hosts.
        }

        return DatabaseProvider.Sqlite;
    }
}
