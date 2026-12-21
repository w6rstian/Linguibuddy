using Linguibuddy.Data.Mongo;
using MongoDB.Driver;

namespace Linguibuddy.Data.Mongo;

public class MongoDatabase
{
    private readonly IMongoDatabase _database;

    public MongoDatabase(string connectionString, string databaseName)
    {
        var client = new MongoClient(connectionString);
        _database = client.GetDatabase(databaseName);
    }

    public IMongoCollection<MongoAppUser> Users => _database.GetCollection<MongoAppUser>("AppUsers");
    public IMongoCollection<MongoWordCollection> Collections => _database.GetCollection<MongoWordCollection>("WordCollections");
    public IMongoCollection<MongoCollectionItem> Items => _database.GetCollection<MongoCollectionItem>("CollectionItems");
    public IMongoCollection<MongoAchievement> Achievements => _database.GetCollection<MongoAchievement>("Achievements");
    public IMongoCollection<MongoUserAchievement> UserAchievements => _database.GetCollection<MongoUserAchievement>("UserAchievements");
    public IMongoCollection<MongoUserLearningDay> LearningDays => _database.GetCollection<MongoUserLearningDay>("UserLearningDays");
    public IMongoCollection<MongoDictionaryWord> Words => _database.GetCollection<MongoDictionaryWord>("DictionaryWords");
    public IMongoCollection<MongoCounter> Counters => _database.GetCollection<MongoCounter>("Counters");

    public async Task<int> NextIdAsync(string name)
    {
        var update = Builders<MongoCounter>.Update.Inc(c => c.Seq, 1);
        var options = new FindOneAndUpdateOptions<MongoCounter>
        {
            IsUpsert = true,
            ReturnDocument = ReturnDocument.After
        };
        var counter = await Counters.FindOneAndUpdateAsync(c => c.Id == name, update, options);
        return counter.Seq;
    }

    public async Task EnsureIndexesAsync()
    {
        await Users.Indexes.CreateOneAsync(new CreateIndexModel<MongoAppUser>(
            Builders<MongoAppUser>.IndexKeys.Descending(u => u.Points)));

        await Collections.Indexes.CreateOneAsync(new CreateIndexModel<MongoWordCollection>(
            Builders<MongoWordCollection>.IndexKeys.Ascending(c => c.UserId)));

        await Items.Indexes.CreateOneAsync(new CreateIndexModel<MongoCollectionItem>(
            Builders<MongoCollectionItem>.IndexKeys.Ascending(i => i.CollectionId)));

        await Items.Indexes.CreateOneAsync(new CreateIndexModel<MongoCollectionItem>(
            Builders<MongoCollectionItem>.IndexKeys.Ascending(i => i.Flashcard.Id)));

        await LearningDays.Indexes.CreateOneAsync(new CreateIndexModel<MongoUserLearningDay>(
            Builders<MongoUserLearningDay>.IndexKeys.Ascending(d => d.AppUserId).Ascending(d => d.Date),
            new CreateIndexOptions { Unique = true }));

        await Words.Indexes.CreateOneAsync(new CreateIndexModel<MongoDictionaryWord>(
            Builders<MongoDictionaryWord>.IndexKeys.Ascending(w => w.WordLower),
            new CreateIndexOptions { Unique = true }));

        await UserAchievements.Indexes.CreateOneAsync(new CreateIndexModel<MongoUserAchievement>(
            Builders<MongoUserAchievement>.IndexKeys.Ascending(a => a.AppUserId)));
    }
}
