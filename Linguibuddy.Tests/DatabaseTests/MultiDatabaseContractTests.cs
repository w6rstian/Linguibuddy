using FluentAssertions;
using Linguibuddy.Data;
using Linguibuddy.Data.Mongo;
using Linguibuddy.Data.ObjectDb;
using Linguibuddy.Helpers;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using Linguibuddy.Repositories;
using Linguibuddy.Repositories.Mongo;
using Linguibuddy.Repositories.ObjectDb;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using Npgsql;

namespace Linguibuddy.Tests.DatabaseTests;

public class MultiDatabaseContractTests
{
    [Theory]
    [InlineData(DatabaseProvider.Sqlite)]
    [InlineData(DatabaseProvider.PostgreSql)]
    [InlineData(DatabaseProvider.ObjectDb)]
    [InlineData(DatabaseProvider.MongoDb)]
    public async Task Provider_SupportsTheAppDatabaseContract(DatabaseProvider provider)
    {
        await using var store = await DatabaseStore.OpenAsync(provider);
        if (store == null)
            return;

        await store.Initializer.InitializeAsync();

        var achievements = await store.Accounts.GetAchievementsAsync();
        achievements.Should().HaveCount(AchievementSeed.All.Length);
        achievements.Should().Contain(a => a.UnlockCondition == AchievementUnlockType.TotalPoints);

        var user = new AppUser
        {
            Id = "user-1",
            UserName = "ada",
            DifficultyLevel = DifficultyLevel.B1,
            Points = 10
        };
        await store.Accounts.AddAsync(user);
        (await store.Accounts.ExistsAsync(user.Id)).Should().BeTrue();
        (await store.Accounts.FindAsync(user.Id))!.DifficultyLevel.Should().Be(DifficultyLevel.B1);

        await store.Accounts.AddUserAchievementsAsync(achievements.Select(a => new UserAchievement
        {
            AppUserId = user.Id,
            AchievementId = a.Id,
            IsUnlocked = false
        }));

        var loaded = await store.AppUsers.GetByIdAsync(user.Id);
        loaded.Should().NotBeNull();
        loaded!.Points = 40;
        store.AppUsers.Update(loaded);
        await store.AppUsers.SaveChangesAsync();
        (await store.AppUsers.GetByIdAsync(user.Id))!.Points.Should().Be(40);

        await store.Accounts.AddAsync(new AppUser { Id = "user-2", UserName = "bob", Points = 5 });
        var top = await store.AppUsers.GetTopUsersAsync(1);
        top.Should().ContainSingle(u => u.Id == user.Id);

        var collection = new WordCollection { Name = "Travel", UserId = user.Id };
        await store.Collections.AddCollectionAsync(collection);
        collection.Id.Should().BeGreaterThan(0);

        var item = new CollectionItem
        {
            CollectionId = collection.Id,
            Word = "apple",
            PartOfSpeech = "noun",
            Definition = "a fruit",
            Example = "an apple a day",
            SavedTranslation = "jabłko",
            Phonetic = "ˈæp.əl",
            Audio = "https://example.test/apple.mp3",
            ImageUrl = "https://example.test/apple.png",
            AddedDate = DateTime.UtcNow,
            FlashcardProgress = new Flashcard
            {
                NextReviewDate = DateTime.UtcNow.AddMinutes(-5),
                LastReviewDate = DateTime.UtcNow.AddDays(-1),
                Interval = 0,
                Repetitions = 0,
                EaseFactor = 2.5
            }
        };
        await store.Collections.AddItemAsync(item);
        item.Id.Should().BeGreaterThan(0);
        item.FlashcardProgress!.Id.Should().BeGreaterThan(0);

        (await store.Collections.ItemExistsAsync(collection.Id, "Apple", "noun", "a fruit")).Should().BeTrue();
        (await store.Collections.ItemExistsAsync(collection.Id, "pear", "noun", "a fruit")).Should().BeFalse();

        var due = await store.Collections.GetDueItemsAsync(collection.Id, DateTime.UtcNow);
        due.Should().ContainSingle();
        due[0].Word.Should().Be("apple");
        due[0].SavedTranslation.Should().Be("jabłko");
        due[0].FlashcardProgress.Should().NotBeNull();

        var flashcard = due[0].FlashcardProgress!;
        flashcard.Repetitions = 3;
        flashcard.Interval = 10;
        flashcard.EaseFactor = 2.6;
        flashcard.NextReviewDate = DateTime.UtcNow.AddDays(10);
        flashcard.LastReviewDate = DateTime.UtcNow;
        await store.Collections.UpdateFlashcardAsync(flashcard);

        (await store.Collections.GetDueItemsAsync(collection.Id, DateTime.UtcNow)).Should().BeEmpty();
        var storedItem = (await store.Collections.GetItemsAsync(collection.Id)).Single();
        storedItem.FlashcardProgress!.Interval.Should().Be(10);
        storedItem.FlashcardProgress.Repetitions.Should().Be(3);

        var collections = await store.Collections.GetUserCollectionsAsync(user.Id);
        collections.Should().ContainSingle(c => c.Name == "Travel");
        collections[0].Items.Should().ContainSingle(i => i.Word == "apple");

        collections[0].AudioBestScore = 80;
        collections[0].AudioLastScore = 70;
        collections[0].AudioLastPlayed = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        collections[0].RequiresAiAnalysis = false;
        await store.Collections.UpdateCollectionAsync(collections[0]);

        var updated = await store.Collections.GetCollectionAsync(collection.Id);
        updated.Should().NotBeNull();
        updated!.AudioBestScore.Should().Be(80);
        updated.AudioLastScore.Should().Be(70);
        updated.RequiresAiAnalysis.Should().BeFalse();

        var word = new DictionaryWord
        {
            Word = "Apple",
            Phonetic = "ˈæp.əl",
            Origin = "Old English",
            Audio = "https://example.test/apple.mp3",
            ImageUrl = "",
            Phonetics =
            [
                new Phonetic { Text = "ˈæp.əl", Audio = "https://example.test/apple.mp3" }
            ],
            Meanings =
            [
                new Meaning
                {
                    PartOfSpeech = "noun",
                    Definitions =
                    [
                        new Definition
                        {
                            DefinitionText = "a fruit",
                            Example = "an apple a day",
                            Translation = "jabłko",
                            Synonyms = ["fruit"],
                            Antonyms = ["nothing"]
                        }
                    ]
                }
            ]
        };
        await store.Words.AddAsync(word);
        word.Id.Should().BeGreaterThan(0);

        var cached = await store.Words.GetByWordAsync("apple");
        cached.Should().NotBeNull();
        cached!.Meanings.Should().ContainSingle();
        cached.Meanings[0].Definitions[0].Synonyms.Should().Equal("fruit");
        cached.Meanings[0].Definitions[0].Antonyms.Should().Equal("nothing");
        cached.Phonetics.Should().ContainSingle(p => p.Text == "ˈæp.əl");

        cached.ImageUrl = "https://example.test/apple.png";
        await store.Words.UpdateAsync(cached);
        (await store.Words.GetIdsWithImagesAsync()).Should().Contain(word.Id);
        (await store.Words.GetIdsWithAudioAndPhoneticAsync()).Should().Contain(word.Id);
        (await store.Words.GetByIdsAsync([word.Id])).Should().ContainSingle(w => w.ImageUrl.Contains("apple.png"));

        var today = DateTime.Today;
        (await store.LearningDays.ExistsAsync(user.Id, today)).Should().BeFalse();
        await store.LearningDays.AddAsync(new UserLearningDay { AppUserId = user.Id, Date = today, Learned = true });
        (await store.LearningDays.ExistsAsync(user.Id, today)).Should().BeTrue();
        (await store.LearningDays.GetLearningDatesAsync(user.Id)).Should().ContainSingle(d => d.Date == today);

        var userAchievements = await store.LoadAchievementsAsync(user.Id);
        userAchievements.Should().HaveCount(achievements.Count);
        userAchievements[0].Achievement.Should().NotBeNull();
        userAchievements[0].IsUnlocked = true;
        userAchievements[0].UnlockDate = today;
        await store.SaveAchievementsAsync();
        (await store.CountUnlockedAsync(user.Id)).Should().Be(1);

        await store.Collections.DeleteItemAsync(storedItem);
        (await store.Collections.GetItemsAsync(collection.Id)).Should().BeEmpty();

        await store.Collections.DeleteCollectionAsync(updated);
        (await store.Collections.GetUserCollectionsAsync(user.Id)).Should().BeEmpty();

        if (provider == DatabaseProvider.PostgreSql)
            await AssertPostgreSqlFeaturesAsync(store.PostgreSqlConnection!);
        if (provider == DatabaseProvider.MongoDb)
            await AssertMongoFeaturesAsync(store.MongoDatabaseName!);
    }

    [Fact]
    public async Task ObjectDb_CanBeReopenedAfterDispose()
    {
        var directory = Path.Combine(Path.GetTempPath(), "linguibuddy-odb-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var first = new ObjectDbContext(directory))
            {
                var initializer = new ObjectDbInitializer(first);
                await initializer.InitializeAsync();
            }

            using var second = new ObjectDbContext(directory);
            var accounts = new ObjectDbUserAccountRepository(second);
            (await accounts.GetAchievementsAsync()).Should().NotBeEmpty();
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void DatabaseSelection_PersistsTheChosenProvider()
    {
        var directory = Path.Combine(Path.GetTempPath(), "linguibuddy-dbselect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var selection = new Linguibuddy.Services.DatabaseSelection(directory, DatabaseProvider.Sqlite, null);
            selection.Select(DatabaseProvider.MongoDb);
            Linguibuddy.Services.DatabaseSelection.Read(directory).Should().Be(DatabaseProvider.MongoDb);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static async Task AssertPostgreSqlFeaturesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using (var enums = new NpgsqlCommand(
                         "select typname from pg_type where typname in ('difficulty_level','achievement_unlock_type','flashcard_progress') order by typname",
                         connection))
        await using (var reader = await enums.ExecuteReaderAsync())
        {
            var names = new List<string>();
            while (await reader.ReadAsync())
                names.Add(reader.GetString(0));
            names.Should().Equal("achievement_unlock_type", "difficulty_level", "flashcard_progress");
        }

        await using (var columns = new NpgsqlCommand(
                         """
                         select table_name, column_name, udt_name
                         from information_schema.columns
                         where (table_name, column_name) in (
                             ('WordCollections','GameStatistics'),
                             ('CollectionItems','SavedWordData'),
                             ('Definition','Synonyms'),
                             ('Definition','Antonyms'))
                         """,
                         connection))
        await using (var reader = await columns.ExecuteReaderAsync())
        {
            var found = new Dictionary<string, string>();
            while (await reader.ReadAsync())
                found[$"{reader.GetString(0)}.{reader.GetString(1)}"] = reader.GetString(2);
            found["WordCollections.GameStatistics"].Should().Be("jsonb");
            found["CollectionItems.SavedWordData"].Should().Be("jsonb");
            found["Definition.Synonyms"].Should().Be("_text");
            found["Definition.Antonyms"].Should().Be("_text");
        }
    }

    private static async Task AssertMongoFeaturesAsync(string databaseName)
    {
        var client = new MongoClient("mongodb://127.0.0.1:27017");
        var database = client.GetDatabase(databaseName);
        var item = await database.GetCollection<MongoCollectionItem>("CollectionItems").Find(FilterDefinition<MongoCollectionItem>.Empty)
            .FirstOrDefaultAsync();
        // The contract deletes the item before this assertion, so inspect the dictionary document instead.
        var word = await database.GetCollection<MongoDictionaryWord>("DictionaryWords")
            .Find(w => w.WordLower == "apple")
            .FirstAsync();
        word.Meanings.Should().ContainSingle();
        word.Meanings[0].Definitions.Should().ContainSingle(d => d.Synonyms.Contains("fruit"));
        word.Phonetics.Should().NotBeEmpty();
        item.Should().BeNull();
    }

    private sealed class DatabaseStore : IAsyncDisposable
    {
        public required IDatabaseInitializer Initializer { get; init; }
        public required IUserAccountRepository Accounts { get; init; }
        public required IAppUserRepository AppUsers { get; init; }
        public required ICollectionRepository Collections { get; init; }
        public required IDictionaryWordRepository Words { get; init; }
        public required IUserLearningDayRepository LearningDays { get; init; }
        public string? PostgreSqlConnection { get; init; }
        public string? MongoDatabaseName { get; init; }

        private Func<string, Task<List<UserAchievement>>>? _loadAchievements;
        private Func<Task>? _saveAchievements;
        private Func<string, Task<int>>? _countUnlocked;
        private Func<ValueTask>? _dispose;

        public Task<List<UserAchievement>> LoadAchievementsAsync(string userId) => _loadAchievements!(userId);
        public Task SaveAchievementsAsync() => _saveAchievements!();
        public Task<int> CountUnlockedAsync(string userId) => _countUnlocked!(userId);

        public static async Task<DatabaseStore?> OpenAsync(DatabaseProvider provider)
        {
            return provider switch
            {
                DatabaseProvider.Sqlite => OpenSqlite(),
                DatabaseProvider.PostgreSql => await OpenPostgreSqlAsync(),
                DatabaseProvider.ObjectDb => OpenObjectDb(),
                DatabaseProvider.MongoDb => await OpenMongoAsync(),
                _ => null
            };
        }

        private static DatabaseStore OpenSqlite()
        {
            var path = Path.Combine(Path.GetTempPath(), "linguibuddy-" + Guid.NewGuid().ToString("N") + ".db");
            var options = new DbContextOptionsBuilder<DataContext>().UseSqlite($"Data Source={path}").Options;
            var db = new DataContext(options);
            return FromEf(db, () =>
            {
                db.Dispose();
                if (File.Exists(path)) File.Delete(path);
                return ValueTask.CompletedTask;
            });
        }

        private static async Task<DatabaseStore?> OpenPostgreSqlAsync()
        {
            var database = "linguibuddy_test_" + Guid.NewGuid().ToString("N");
            var admin = "Host=127.0.0.1;Port=5432;Database=linguibuddy;Username=linguibuddy;Password=linguibuddy";
            try
            {
                await using var connection = new NpgsqlConnection(admin);
                await connection.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", connection);
                await create.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("PostgreSQL is required for the object-relational contract test.", ex);
            }

            var connectionString =
                $"Host=127.0.0.1;Port=5432;Database={database};Username=linguibuddy;Password=linguibuddy";
            var options = new DbContextOptionsBuilder<DataContext>()
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MapEnum<DifficultyLevel>("difficulty_level");
                    npgsql.MapEnum<AchievementUnlockType>("achievement_unlock_type");
                    npgsql.MapEnum<FlashcardStage>("flashcard_progress");
                })
                .Options;
            var db = new DataContext(options);
            var store = FromEf(db, async () =>
            {
                db.Dispose();
                NpgsqlConnection.ClearAllPools();
                await using var connection = new NpgsqlConnection(admin);
                await connection.OpenAsync();
                await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", connection);
                await drop.ExecuteNonQueryAsync();
            });
            store.GetType(); // keep analyzer quiet if needed
            return new DatabaseStore
            {
                Initializer = store.Initializer,
                Accounts = store.Accounts,
                AppUsers = store.AppUsers,
                Collections = store.Collections,
                Words = store.Words,
                LearningDays = store.LearningDays,
                PostgreSqlConnection = connectionString,
                _loadAchievements = store._loadAchievements,
                _saveAchievements = store._saveAchievements,
                _countUnlocked = store._countUnlocked,
                _dispose = store._dispose
            };
        }

        private static DatabaseStore OpenObjectDb()
        {
            var directory = Path.Combine(Path.GetTempPath(), "linguibuddy-odb-" + Guid.NewGuid().ToString("N"));
            var context = new ObjectDbContext(directory);
            var auth = new FixedAuth("user-1");
            var achievements = new ObjectDbAchievementRepository(context, auth);
            return new DatabaseStore
            {
                Initializer = new ObjectDbInitializer(context),
                Accounts = new ObjectDbUserAccountRepository(context),
                AppUsers = new ObjectDbAppUserRepository(context),
                Collections = new ObjectDbCollectionRepository(context),
                Words = new ObjectDbDictionaryWordRepository(context),
                LearningDays = new ObjectDbUserLearningDayRepository(context),
                _loadAchievements = async _ => await achievements.GetUserAchievementsAsync(),
                _saveAchievements = () => achievements.SaveChangesAsync(),
                _countUnlocked = async _ => await achievements.GetUnlockedAchievementsCountAsync(),
                _dispose = () =>
                {
                    context.Dispose();
                    if (Directory.Exists(directory))
                        Directory.Delete(directory, true);
                    return ValueTask.CompletedTask;
                }
            };
        }

        private static async Task<DatabaseStore?> OpenMongoAsync()
        {
            var databaseName = "linguibuddy_test_" + Guid.NewGuid().ToString("N");
            try
            {
                var client = new MongoClient("mongodb://127.0.0.1:27017");
                await client.GetDatabase("admin").RunCommandAsync<MongoDB.Bson.BsonDocument>(
                    new MongoDB.Bson.BsonDocument("ping", 1));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("MongoDB is required for the NoSQL contract test.", ex);
            }

            var mongo = new MongoDatabase("mongodb://127.0.0.1:27017", databaseName);
            var auth = new FixedAuth("user-1");
            var achievements = new MongoAchievementRepository(mongo, auth);
            return new DatabaseStore
            {
                Initializer = new MongoDatabaseInitializer(mongo),
                Accounts = new MongoUserAccountRepository(mongo),
                AppUsers = new MongoAppUserRepository(mongo),
                Collections = new MongoCollectionRepository(mongo),
                Words = new MongoDictionaryWordRepository(mongo),
                LearningDays = new MongoUserLearningDayRepository(mongo),
                MongoDatabaseName = databaseName,
                _loadAchievements = async _ => await achievements.GetUserAchievementsAsync(),
                _saveAchievements = () => achievements.SaveChangesAsync(),
                _countUnlocked = async _ => await achievements.GetUnlockedAchievementsCountAsync(),
                _dispose = async () =>
                {
                    await new MongoClient("mongodb://127.0.0.1:27017").DropDatabaseAsync(databaseName);
                }
            };
        }

        private static DatabaseStore FromEf(DataContext db, Func<ValueTask> dispose)
        {
            var auth = new FixedAuth("user-1");
            var achievements = new AchievementRepository(db, auth);
            return new DatabaseStore
            {
                Initializer = new EfDatabaseInitializer(db),
                Accounts = new EfUserAccountRepository(db),
                AppUsers = new AppUserRepository(db),
                Collections = new EfCollectionRepository(db),
                Words = new EfDictionaryWordRepository(db),
                LearningDays = new UserLearningDayRepository(db),
                _loadAchievements = async _ => await achievements.GetUserAchievementsAsync(),
                _saveAchievements = () => achievements.SaveChangesAsync(),
                _countUnlocked = async _ => await achievements.GetUnlockedAchievementsCountAsync(),
                _dispose = dispose
            };
        }

        public async ValueTask DisposeAsync()
        {
            if (_dispose != null)
                await _dispose();
        }

        private sealed class FixedAuth(string userId) : IAuthService
        {
            public string CurrentUserId => userId;
        }
    }
}
