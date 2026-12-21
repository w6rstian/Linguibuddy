using Linguibuddy.Helpers;

namespace Linguibuddy.Interfaces;

public interface IDatabaseSelection
{
    DatabaseProvider Selected { get; }
    DatabaseProvider Active { get; }
    string? StartupWarning { get; }
    IReadOnlyList<DatabaseProvider> Available { get; }
    void Select(DatabaseProvider provider);
}
