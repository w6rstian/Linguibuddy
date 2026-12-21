using Linguibuddy.Data;
using Linguibuddy.Data.Mongo;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using MongoDB.Driver;

namespace Linguibuddy.Repositories.Mongo;

public class MongoCollectionRepository : ICollectionRepository
{
    private readonly MongoDatabase _db;

    public MongoCollectionRepository(MongoDatabase db) => _db = db;

    public async Task<List<WordCollection>> GetUserCollectionsAsync(string userId)
    {
        var collections = await _db.Collections.Find(c => c.UserId == userId).ToListAsync();
        var result = new List<WordCollection>();
        foreach (var collection in collections)
        {
            var model = MongoMapper.ToModel(collection);
            var items = await _db.Items.Find(i => i.CollectionId == collection.Id).ToListAsync();
            model.Items = items.Select(MongoMapper.ToModel).ToList();
            result.Add(model);
        }

        return result;
    }

    public async Task<WordCollection?> GetCollectionAsync(int id)
    {
        var collection = await _db.Collections.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (collection == null) return null;
        var model = MongoMapper.ToModel(collection);
        var items = await _db.Items.Find(i => i.CollectionId == id).ToListAsync();
        model.Items = items.Select(MongoMapper.ToModel).ToList();
        return model;
    }

    public async Task AddCollectionAsync(WordCollection collection)
    {
        if (collection.Id == 0)
            collection.Id = await _db.NextIdAsync("WordCollections");
        await _db.Collections.InsertOneAsync(MongoMapper.ToDocument(collection));
    }

    public async Task UpdateCollectionAsync(WordCollection collection)
    {
        await _db.Collections.ReplaceOneAsync(c => c.Id == collection.Id, MongoMapper.ToDocument(collection));
    }

    public async Task DeleteCollectionAsync(WordCollection collection)
    {
        await _db.Items.DeleteManyAsync(i => i.CollectionId == collection.Id);
        await _db.Collections.DeleteOneAsync(c => c.Id == collection.Id);
    }

    public async Task<List<CollectionItem>> GetItemsAsync(int collectionId)
    {
        var items = await _db.Items.Find(i => i.CollectionId == collectionId).SortBy(i => i.AddedDate).ToListAsync();
        return items.Select(MongoMapper.ToModel).ToList();
    }

    public async Task<List<CollectionItem>> GetDueItemsAsync(int collectionId, DateTime utcNow)
    {
        var filter = Builders<MongoCollectionItem>.Filter.And(
            Builders<MongoCollectionItem>.Filter.Eq(i => i.CollectionId, collectionId),
            Builders<MongoCollectionItem>.Filter.Lte(i => i.Flashcard.NextReviewDate, utcNow));
        var items = await _db.Items.Find(filter).SortBy(i => i.Flashcard.NextReviewDate).ToListAsync();
        return items.Select(MongoMapper.ToModel).ToList();
    }

    public async Task UpdateFlashcardAsync(Flashcard flashcard)
    {
        var item = await _db.Items.Find(i => i.Flashcard.Id == flashcard.Id).FirstOrDefaultAsync();
        if (item == null) return;

        item.Flashcard.NextReviewDate = flashcard.NextReviewDate;
        item.Flashcard.LastReviewDate = flashcard.LastReviewDate;
        item.Flashcard.Interval = flashcard.Interval;
        item.Flashcard.Repetitions = flashcard.Repetitions;
        item.Flashcard.EaseFactor = flashcard.EaseFactor;
        item.FlashcardProgress = MongoMapper.StageFor(flashcard);
        await _db.Items.ReplaceOneAsync(i => i.Id == item.Id, item);
    }

    public async Task<bool> ItemExistsAsync(int collectionId, string word, string partOfSpeech, string definition)
    {
        var items = await _db.Items.Find(i => i.CollectionId == collectionId).ToListAsync();
        return items.Any(i =>
            string.Equals(i.SavedWordData.Word, word, StringComparison.OrdinalIgnoreCase) &&
            i.SavedWordData.PartOfSpeech == partOfSpeech &&
            i.SavedWordData.Definition == definition);
    }

    public async Task AddItemAsync(CollectionItem item)
    {
        if (item.Id == 0)
            item.Id = await _db.NextIdAsync("CollectionItems");

        item.FlashcardProgress ??= new Flashcard();
        if (item.FlashcardProgress.Id == 0)
            item.FlashcardProgress.Id = await _db.NextIdAsync("Flashcards");
        item.FlashcardProgress.CollectionItemId = item.Id;

        var document = new MongoCollectionItem
        {
            Id = item.Id,
            CollectionId = item.CollectionId,
            DefinitionId = item.DefinitionId,
            AddedDate = item.AddedDate,
            FlashcardProgress = MongoMapper.StageFor(item.FlashcardProgress),
            SavedWordData = SavedWordData.From(item),
            Flashcard = new MongoFlashcard
            {
                Id = item.FlashcardProgress.Id,
                NextReviewDate = item.FlashcardProgress.NextReviewDate,
                LastReviewDate = item.FlashcardProgress.LastReviewDate,
                Interval = item.FlashcardProgress.Interval,
                Repetitions = item.FlashcardProgress.Repetitions,
                EaseFactor = item.FlashcardProgress.EaseFactor
            }
        };
        await _db.Items.InsertOneAsync(document);
    }

    public Task DeleteItemAsync(CollectionItem item)
    {
        return _db.Items.DeleteOneAsync(i => i.Id == item.Id);
    }
}

public class MongoDictionaryWordRepository : IDictionaryWordRepository
{
    private readonly MongoDatabase _db;

    public MongoDictionaryWordRepository(MongoDatabase db) => _db = db;

    public async Task<DictionaryWord?> GetByWordAsync(string word)
    {
        var search = word.Trim().ToLowerInvariant();
        var document = await _db.Words.Find(w => w.WordLower == search).FirstOrDefaultAsync();
        return document == null ? null : MongoMapper.ToModel(document);
    }

    public async Task AddAsync(DictionaryWord word)
    {
        if (word.Id == 0)
            word.Id = await _db.NextIdAsync("DictionaryWords");

        foreach (var phonetic in word.Phonetics)
            if (phonetic.Id == 0) phonetic.Id = await _db.NextIdAsync("Phonetics");

        foreach (var meaning in word.Meanings)
        {
            if (meaning.Id == 0) meaning.Id = await _db.NextIdAsync("Meanings");
            foreach (var definition in meaning.Definitions)
                if (definition.Id == 0) definition.Id = await _db.NextIdAsync("Definitions");
        }

        await _db.Words.InsertOneAsync(MongoMapper.ToDocument(word));
    }

    public async Task UpdateAsync(DictionaryWord word)
    {
        var document = MongoMapper.ToDocument(word);
        await _db.Words.ReplaceOneAsync(w => w.Id == word.Id, document);
    }

    public async Task<List<DictionaryWord>> GetByIdsAsync(IReadOnlyCollection<int> ids)
    {
        var documents = await _db.Words.Find(w => ids.Contains(w.Id)).ToListAsync();
        return documents.Select(MongoMapper.ToModel).ToList();
    }

    public async Task<List<int>> GetIdsWithAudioAndPhoneticAsync()
    {
        var filter = Builders<MongoDictionaryWord>.Filter.And(
            Builders<MongoDictionaryWord>.Filter.Ne(w => w.Audio, ""),
            Builders<MongoDictionaryWord>.Filter.Ne(w => w.Phonetic, ""));
        return await _db.Words.Find(filter).Project(w => w.Id).ToListAsync();
    }

    public async Task<List<int>> GetIdsWithImagesAsync()
    {
        var filter = Builders<MongoDictionaryWord>.Filter.And(
            Builders<MongoDictionaryWord>.Filter.Ne(w => w.Audio, ""),
            Builders<MongoDictionaryWord>.Filter.Ne(w => w.Phonetic, ""),
            Builders<MongoDictionaryWord>.Filter.Ne(w => w.ImageUrl, ""));
        return await _db.Words.Find(filter).Project(w => w.Id).ToListAsync();
    }
}

public class MongoUserAccountRepository : IUserAccountRepository
{
    private readonly MongoDatabase _db;

    public MongoUserAccountRepository(MongoDatabase db) => _db = db;

    public async Task<bool> ExistsAsync(string userId)
    {
        return await _db.Users.Find(u => u.Id == userId).AnyAsync();
    }

    public async Task<AppUser?> FindAsync(string userId)
    {
        var user = await _db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user == null ? null : MongoMapper.ToModel(user);
    }

    public Task AddAsync(AppUser user)
    {
        return _db.Users.InsertOneAsync(MongoMapper.ToDocument(user));
    }

    public async Task<List<Achievement>> GetAchievementsAsync()
    {
        var achievements = await _db.Achievements.Find(FilterDefinition<MongoAchievement>.Empty).ToListAsync();
        return achievements.Select(MongoMapper.ToModel).ToList();
    }

    public async Task<List<UserAchievement>> GetUserAchievementsAsync(string userId)
    {
        var rows = await _db.UserAchievements.Find(a => a.AppUserId == userId).ToListAsync();
        return rows.Select(row => new UserAchievement
        {
            Id = row.Id,
            AppUserId = row.AppUserId,
            AchievementId = row.AchievementId,
            IsUnlocked = row.IsUnlocked,
            UnlockDate = row.UnlockDate
        }).ToList();
    }

    public async Task AddUserAchievementsAsync(IEnumerable<UserAchievement> achievements)
    {
        var documents = new List<MongoUserAchievement>();
        foreach (var achievement in achievements)
        {
            if (achievement.Id == 0)
                achievement.Id = await _db.NextIdAsync("UserAchievements");
            documents.Add(new MongoUserAchievement
            {
                Id = achievement.Id,
                AppUserId = achievement.AppUserId,
                AchievementId = achievement.AchievementId,
                IsUnlocked = achievement.IsUnlocked,
                UnlockDate = achievement.UnlockDate
            });
        }

        if (documents.Count > 0)
            await _db.UserAchievements.InsertManyAsync(documents);
    }
}

public class MongoAppUserRepository : IAppUserRepository
{
    private readonly MongoDatabase _db;
    private readonly Dictionary<string, AppUser> _tracked = new();

    public MongoAppUserRepository(MongoDatabase db) => _db = db;

    public async Task<AppUser?> GetByIdAsync(string userId)
    {
        var user = await _db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user == null) return null;
        var model = MongoMapper.ToModel(user);
        _tracked[userId] = model;
        return model;
    }

    public async Task AddAsync(AppUser user)
    {
        await _db.Users.InsertOneAsync(MongoMapper.ToDocument(user));
        _tracked[user.Id] = user;
    }

    public void Update(AppUser user) => _tracked[user.Id] = user;

    public async Task SaveChangesAsync()
    {
        foreach (var user in _tracked.Values)
            await _db.Users.ReplaceOneAsync(u => u.Id == user.Id, MongoMapper.ToDocument(user));
    }

    public async Task<List<AppUser>> GetTopUsersAsync(int count)
    {
        var users = await _db.Users.Aggregate()
            .SortByDescending(u => u.Points)
            .Limit(count)
            .ToListAsync();
        return users.Select(MongoMapper.ToModel).ToList();
    }
}

public class MongoAchievementRepository : IAchievementRepository
{
    private readonly IAuthService _authService;
    private readonly MongoDatabase _db;
    private List<UserAchievement> _tracked = [];

    public MongoAchievementRepository(MongoDatabase db, IAuthService authService)
    {
        _db = db;
        _authService = authService;
    }

    public async Task<List<UserAchievement>> GetUserAchievementsAsync()
    {
        _tracked = await LoadAsync();
        return _tracked;
    }

    public Task<List<UserAchievement>> GetUserAchievementsAsNoTrackingAsync() => LoadAsync();

    public async Task<int> GetUnlockedAchievementsCountAsync()
    {
        var userId = _authService.CurrentUserId;
        return (int)await _db.UserAchievements.CountDocumentsAsync(a => a.AppUserId == userId && a.IsUnlocked);
    }

    public async Task SaveChangesAsync()
    {
        foreach (var achievement in _tracked)
        {
            await _db.UserAchievements.ReplaceOneAsync(a => a.Id == achievement.Id, new MongoUserAchievement
            {
                Id = achievement.Id,
                AppUserId = achievement.AppUserId,
                AchievementId = achievement.AchievementId,
                IsUnlocked = achievement.IsUnlocked,
                UnlockDate = achievement.UnlockDate
            });
        }
    }

    private async Task<List<UserAchievement>> LoadAsync()
    {
        var userId = _authService.CurrentUserId;
        var rows = await _db.UserAchievements.Find(a => a.AppUserId == userId).ToListAsync();
        var achievements = await _db.Achievements.Find(FilterDefinition<MongoAchievement>.Empty).ToListAsync();
        var byId = achievements.ToDictionary(a => a.Id);

        return rows.Select(row => new UserAchievement
        {
            Id = row.Id,
            AppUserId = row.AppUserId,
            AchievementId = row.AchievementId,
            IsUnlocked = row.IsUnlocked,
            UnlockDate = row.UnlockDate,
            Achievement = byId.TryGetValue(row.AchievementId, out var achievement)
                ? MongoMapper.ToModel(achievement)
                : new Achievement { Id = row.AchievementId }
        }).ToList();
    }
}

public class MongoUserLearningDayRepository : IUserLearningDayRepository
{
    private readonly MongoDatabase _db;

    public MongoUserLearningDayRepository(MongoDatabase db) => _db = db;

    public async Task<bool> ExistsAsync(string userId, DateTime date)
    {
        var day = UtcDay(date);
        return await _db.LearningDays.Find(d => d.AppUserId == userId && d.Date == day).AnyAsync();
    }

    public async Task AddAsync(UserLearningDay day)
    {
        if (day.Id == 0)
            day.Id = await _db.NextIdAsync("UserLearningDays");

        await _db.LearningDays.InsertOneAsync(new MongoUserLearningDay
        {
            Id = day.Id,
            AppUserId = day.AppUserId,
            Date = UtcDay(day.Date),
            Learned = day.Learned
        });
    }

    public async Task<List<DateTime>> GetLearningDatesAsync(string userId)
    {
        var days = await _db.LearningDays.Find(d => d.AppUserId == userId)
            .SortByDescending(d => d.Date)
            .ToListAsync();
        return days.Select(d => DateTime.SpecifyKind(d.Date.Date, DateTimeKind.Unspecified)).ToList();
    }

    // MongoDB stores dates as UTC. Learning days are calendar dates, so keep them at UTC midnight.
    private static DateTime UtcDay(DateTime date) => DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
}

public class MongoDatabaseInitializer : IDatabaseInitializer
{
    private readonly MongoDatabase _db;

    public MongoDatabaseInitializer(MongoDatabase db) => _db = db;

    public async Task InitializeAsync()
    {
        await _db.EnsureIndexesAsync();
        if (await _db.Achievements.CountDocumentsAsync(FilterDefinition<MongoAchievement>.Empty) > 0)
            return;

        await _db.Achievements.InsertManyAsync(AchievementSeed.All.Select(a => new MongoAchievement
        {
            Id = a.Id,
            Name = a.Name,
            Description = a.Description,
            IconUrl = a.IconUrl,
            LockedIconUrl = a.LockedIconUrl,
            UnlockCondition = a.UnlockCondition,
            UnlockTargetValue = a.UnlockTargetValue
        }));
    }
}
