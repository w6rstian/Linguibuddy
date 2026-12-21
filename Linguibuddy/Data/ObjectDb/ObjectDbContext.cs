using BTDB.KVDBLayer;
using BTDB.ODBLayer;

namespace Linguibuddy.Data.ObjectDb;

public sealed class ObjectDbContext : IDisposable
{
    private readonly IFileCollection _files;
    private readonly IKeyValueDB _keyValueDb;

    public ObjectDbContext(string directory)
    {
        Directory.CreateDirectory(directory);
        _files = new OnDiskFileCollection(directory, FileAccess.ReadWrite);
        _keyValueDb = new BTreeKeyValueDB(_files);
        Database = new ObjectDB();
        Database.Open(_keyValueDb, true);

        using var tr = Database.StartTransaction();
        tr.GetRelation<IAppUserRelation>();
        tr.GetRelation<IWordCollectionRelation>();
        tr.GetRelation<ICollectionItemRelation>();
        tr.GetRelation<IAchievementRelation>();
        tr.GetRelation<IUserAchievementRelation>();
        tr.GetRelation<IUserLearningDayRelation>();
        tr.GetRelation<IDictionaryWordRelation>();
        tr.Singleton<OdbIdCounters>();
        tr.Commit();
    }

    public IObjectDB Database { get; }

    public SemaphoreSlim WriteLock { get; } = new(1, 1);

    public void Dispose()
    {
        Database.Dispose();
        // ObjectDB.Open was given ownership of the key-value store, but the file
        // collection is ours and must be closed so the directory can be reopened.
        _files.Dispose();
        WriteLock.Dispose();
    }
}
