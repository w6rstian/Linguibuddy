using Linguibuddy.Data;
using Linguibuddy.Data.ObjectDb;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;

namespace Linguibuddy.Repositories.ObjectDb;

public class ObjectDbCollectionRepository : ICollectionRepository
{
    private readonly ObjectDbContext _db;

    public ObjectDbCollectionRepository(ObjectDbContext db) => _db = db;

    public Task<List<WordCollection>> GetUserCollectionsAsync(string userId) => ReadAsync(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var collections = tr.GetRelation<IWordCollectionRelation>().FindByUserId(userId).ToList();
        var items = tr.GetRelation<ICollectionItemRelation>();
        return collections.Select(collection =>
        {
            var model = ObjectDbMapper.ToModel(collection);
            model.Items = items.FindByCollectionId(collection.Id).Select(ObjectDbMapper.ToModel).ToList();
            return model;
        }).ToList();
    });

    public Task<WordCollection?> GetCollectionAsync(int id) => ReadAsync(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var collection = tr.GetRelation<IWordCollectionRelation>().FindByIdOrDefault(id);
        if (collection == null) return null;
        var model = ObjectDbMapper.ToModel(collection);
        model.Items = tr.GetRelation<ICollectionItemRelation>().FindByCollectionId(id).Select(ObjectDbMapper.ToModel).ToList();
        return model;
    });

    public Task AddCollectionAsync(WordCollection collection) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        var counters = tr.Singleton<OdbIdCounters>();
        if (collection.Id == 0)
            collection.Id = counters.NextCollectionId++;
        tr.GetRelation<IWordCollectionRelation>().Insert(ObjectDbMapper.ToEntity(collection));
        tr.Commit();
    });

    public Task UpdateCollectionAsync(WordCollection collection) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        tr.GetRelation<IWordCollectionRelation>().Update(ObjectDbMapper.ToEntity(collection));
        tr.Commit();
    });

    public Task DeleteCollectionAsync(WordCollection collection) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        var items = tr.GetRelation<ICollectionItemRelation>();
        foreach (var item in items.FindByCollectionId(collection.Id).ToList())
            items.RemoveById(item.Id);
        tr.GetRelation<IWordCollectionRelation>().RemoveById(collection.Id);
        tr.Commit();
    });

    public Task<List<CollectionItem>> GetItemsAsync(int collectionId) => ReadAsync(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<ICollectionItemRelation>()
            .FindByCollectionId(collectionId)
            .Select(ObjectDbMapper.ToModel)
            .OrderBy(i => i.AddedDate)
            .ToList();
    });

    public Task<List<CollectionItem>> GetDueItemsAsync(int collectionId, DateTime utcNow) => ReadAsync(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<ICollectionItemRelation>()
            .FindByCollectionId(collectionId)
            .Select(ObjectDbMapper.ToModel)
            .Where(i => i.FlashcardProgress != null && i.FlashcardProgress.NextReviewDate <= utcNow)
            .OrderBy(i => i.FlashcardProgress!.NextReviewDate)
            .ToList();
    });

    public Task UpdateFlashcardAsync(Flashcard flashcard) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        var items = tr.GetRelation<ICollectionItemRelation>();
        var item = items.FindByFlashcardId(flashcard.Id).FirstOrDefault();
        if (item == null) return;
        item.Flashcard.NextReviewDate = flashcard.NextReviewDate;
        item.Flashcard.LastReviewDate = flashcard.LastReviewDate;
        item.Flashcard.Interval = flashcard.Interval;
        item.Flashcard.Repetitions = flashcard.Repetitions;
        item.Flashcard.EaseFactor = flashcard.EaseFactor;
        item.FlashcardProgress = ObjectDbMapper.StageFor(flashcard);
        items.Update(item);
        tr.Commit();
    });

    public Task<bool> ItemExistsAsync(int collectionId, string word, string partOfSpeech, string definition) => ReadAsync(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<ICollectionItemRelation>()
            .FindByCollectionId(collectionId)
            .Any(i => string.Equals(i.SavedWordData.Word, word, StringComparison.OrdinalIgnoreCase)
                      && i.SavedWordData.PartOfSpeech == partOfSpeech
                      && i.SavedWordData.Definition == definition);
    });

    public Task AddItemAsync(CollectionItem item) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        var counters = tr.Singleton<OdbIdCounters>();
        if (item.Id == 0) item.Id = counters.NextItemId++;
        item.FlashcardProgress ??= new Flashcard();
        if (item.FlashcardProgress.Id == 0) item.FlashcardProgress.Id = counters.NextFlashcardId++;
        item.FlashcardProgress.CollectionItemId = item.Id;
        tr.GetRelation<ICollectionItemRelation>().Insert(ObjectDbMapper.ToEntity(item));
        tr.Commit();
    });

    public Task DeleteItemAsync(CollectionItem item) => WriteAsync(() =>
    {
        using var tr = _db.Database.StartTransaction();
        tr.GetRelation<ICollectionItemRelation>().RemoveById(item.Id);
        tr.Commit();
    });

    private Task<T> ReadAsync<T>(Func<T> action) => Task.Run(action);

    private async Task WriteAsync(Action action)
    {
        await _db.WriteLock.WaitAsync();
        try { await Task.Run(action); }
        finally { _db.WriteLock.Release(); }
    }
}

public class ObjectDbDictionaryWordRepository : IDictionaryWordRepository
{
    private readonly ObjectDbContext _db;

    public ObjectDbDictionaryWordRepository(ObjectDbContext db) => _db = db;

    public Task<DictionaryWord?> GetByWordAsync(string word) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var found = tr.GetRelation<IDictionaryWordRelation>().FindByWordOrDefault(word.Trim().ToLowerInvariant());
        return found == null ? null : ObjectDbMapper.ToModel(found);
    });

    public async Task AddAsync(DictionaryWord word)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var counters = tr.Singleton<OdbIdCounters>();
                if (word.Id == 0) word.Id = counters.NextWordId++;
                foreach (var phonetic in word.Phonetics)
                    if (phonetic.Id == 0) phonetic.Id = counters.NextPhoneticId++;
                foreach (var meaning in word.Meanings)
                {
                    if (meaning.Id == 0) meaning.Id = counters.NextMeaningId++;
                    foreach (var definition in meaning.Definitions)
                        if (definition.Id == 0) definition.Id = counters.NextDefinitionId++;
                }

                tr.GetRelation<IDictionaryWordRelation>().Insert(ObjectDbMapper.ToEntity(word));
                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    public async Task UpdateAsync(DictionaryWord word)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                tr.GetRelation<IDictionaryWordRelation>().Update(ObjectDbMapper.ToEntity(word));
                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    public Task<List<DictionaryWord>> GetByIdsAsync(IReadOnlyCollection<int> ids) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var relation = tr.GetRelation<IDictionaryWordRelation>();
        return ids.Select(relation.FindByIdOrDefault).Where(w => w != null).Select(w => ObjectDbMapper.ToModel(w!)).ToList();
    });

    public Task<List<int>> GetIdsWithAudioAndPhoneticAsync() => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IDictionaryWordRelation>().ListById()
            .Where(w => !string.IsNullOrEmpty(w.Audio) && !string.IsNullOrEmpty(w.Phonetic))
            .Select(w => w.Id)
            .ToList();
    });

    public Task<List<int>> GetIdsWithImagesAsync() => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IDictionaryWordRelation>().ListById()
            .Where(w => !string.IsNullOrEmpty(w.Audio) && !string.IsNullOrEmpty(w.Phonetic) && !string.IsNullOrEmpty(w.ImageUrl))
            .Select(w => w.Id)
            .ToList();
    });
}

public class ObjectDbUserAccountRepository : IUserAccountRepository
{
    private readonly ObjectDbContext _db;

    public ObjectDbUserAccountRepository(ObjectDbContext db) => _db = db;

    public Task<bool> ExistsAsync(string userId) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IAppUserRelation>().FindByIdOrDefault(userId) != null;
    });

    public Task<AppUser?> FindAsync(string userId) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var user = tr.GetRelation<IAppUserRelation>().FindByIdOrDefault(userId);
        return user == null ? null : ObjectDbMapper.ToModel(user);
    });

    public async Task AddAsync(AppUser user)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                tr.GetRelation<IAppUserRelation>().Insert(ObjectDbMapper.ToEntity(user));
                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    public Task<List<Achievement>> GetAchievementsAsync() => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IAchievementRelation>().ListById().Select(ObjectDbMapper.ToModel).ToList();
    });

    public Task<List<UserAchievement>> GetUserAchievementsAsync(string userId) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IUserAchievementRelation>().FindByAppUserId(userId).Select(row => new UserAchievement
        {
            Id = row.Id,
            AppUserId = row.AppUserId,
            AchievementId = row.AchievementId,
            IsUnlocked = row.IsUnlocked,
            UnlockDate = row.UnlockDate
        }).ToList();
    });

    public async Task AddUserAchievementsAsync(IEnumerable<UserAchievement> achievements)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var counters = tr.Singleton<OdbIdCounters>();
                var relation = tr.GetRelation<IUserAchievementRelation>();
                foreach (var achievement in achievements)
                {
                    if (achievement.Id == 0) achievement.Id = counters.NextUserAchievementId++;
                    relation.Insert(new OdbUserAchievement
                    {
                        Id = achievement.Id,
                        AppUserId = achievement.AppUserId,
                        AchievementId = achievement.AchievementId,
                        IsUnlocked = achievement.IsUnlocked,
                        UnlockDate = achievement.UnlockDate
                    });
                }

                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }
}

public class ObjectDbAppUserRepository : IAppUserRepository
{
    private readonly ObjectDbContext _db;
    private readonly Dictionary<string, AppUser> _tracked = new();

    public ObjectDbAppUserRepository(ObjectDbContext db) => _db = db;

    public Task<AppUser?> GetByIdAsync(string userId) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var user = tr.GetRelation<IAppUserRelation>().FindByIdOrDefault(userId);
        if (user == null) return null;
        var model = ObjectDbMapper.ToModel(user);
        _tracked[userId] = model;
        return model;
    });

    public async Task AddAsync(AppUser user)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                tr.GetRelation<IAppUserRelation>().Insert(ObjectDbMapper.ToEntity(user));
                tr.Commit();
            });
            _tracked[user.Id] = user;
        }
        finally { _db.WriteLock.Release(); }
    }

    public void Update(AppUser user) => _tracked[user.Id] = user;

    public async Task SaveChangesAsync()
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var relation = tr.GetRelation<IAppUserRelation>();
                foreach (var user in _tracked.Values)
                    relation.Update(ObjectDbMapper.ToEntity(user));
                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    public Task<List<AppUser>> GetTopUsersAsync(int count) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IAppUserRelation>().ListById()
            .OrderByDescending(u => u.Points)
            .Take(count)
            .Select(ObjectDbMapper.ToModel)
            .ToList();
    });
}

public class ObjectDbAchievementRepository : IAchievementRepository
{
    private readonly IAuthService _authService;
    private readonly ObjectDbContext _db;
    private List<UserAchievement> _tracked = [];

    public ObjectDbAchievementRepository(ObjectDbContext db, IAuthService authService)
    {
        _db = db;
        _authService = authService;
    }

    public Task<List<UserAchievement>> GetUserAchievementsAsync() => Task.Run(() =>
    {
        _tracked = Load();
        return _tracked;
    });

    public Task<List<UserAchievement>> GetUserAchievementsAsNoTrackingAsync() => Task.Run(Load);

    public Task<int> GetUnlockedAchievementsCountAsync() => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IUserAchievementRelation>()
            .FindByAppUserId(_authService.CurrentUserId)
            .Count(a => a.IsUnlocked);
    });

    public async Task SaveChangesAsync()
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var relation = tr.GetRelation<IUserAchievementRelation>();
                foreach (var achievement in _tracked)
                {
                    relation.Update(new OdbUserAchievement
                    {
                        Id = achievement.Id,
                        AppUserId = achievement.AppUserId,
                        AchievementId = achievement.AchievementId,
                        IsUnlocked = achievement.IsUnlocked,
                        UnlockDate = achievement.UnlockDate
                    });
                }

                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    private List<UserAchievement> Load()
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var achievements = tr.GetRelation<IAchievementRelation>().ListById().ToDictionary(a => a.Id);
        return tr.GetRelation<IUserAchievementRelation>()
            .FindByAppUserId(_authService.CurrentUserId)
            .Select(row => new UserAchievement
            {
                Id = row.Id,
                AppUserId = row.AppUserId,
                AchievementId = row.AchievementId,
                IsUnlocked = row.IsUnlocked,
                UnlockDate = row.UnlockDate,
                Achievement = achievements.TryGetValue(row.AchievementId, out var achievement)
                    ? ObjectDbMapper.ToModel(achievement)
                    : new Achievement { Id = row.AchievementId }
            })
            .ToList();
    }
}

public class ObjectDbUserLearningDayRepository : IUserLearningDayRepository
{
    private readonly ObjectDbContext _db;

    public ObjectDbUserLearningDayRepository(ObjectDbContext db) => _db = db;

    public Task<bool> ExistsAsync(string userId, DateTime date) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        var ticks = date.Date.Ticks;
        return tr.GetRelation<IUserLearningDayRelation>().FindByUserDate(userId).Any(d => d.DateTicks == ticks);
    });

    public async Task AddAsync(UserLearningDay day)
    {
        await _db.WriteLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var counters = tr.Singleton<OdbIdCounters>();
                if (day.Id == 0) day.Id = counters.NextLearningDayId++;
                tr.GetRelation<IUserLearningDayRelation>().Insert(new OdbUserLearningDay
                {
                    Id = day.Id,
                    AppUserId = day.AppUserId,
                    DateTicks = day.Date.Date.Ticks,
                    Learned = day.Learned
                });
                tr.Commit();
            });
        }
        finally { _db.WriteLock.Release(); }
    }

    public Task<List<DateTime>> GetLearningDatesAsync(string userId) => Task.Run(() =>
    {
        using var tr = _db.Database.StartReadOnlyTransaction();
        return tr.GetRelation<IUserLearningDayRelation>()
            .FindByUserDate(userId)
            .Select(d => new DateTime(d.DateTicks))
            .OrderByDescending(d => d)
            .ToList();
    });
}

public class ObjectDbInitializer : IDatabaseInitializer
{
    private readonly ObjectDbContext _db;

    public ObjectDbInitializer(ObjectDbContext db) => _db = db;

    public async Task InitializeAsync()
    {
        await _db.WriteLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() =>
            {
                using var tr = _db.Database.StartTransaction();
                var achievements = tr.GetRelation<IAchievementRelation>();
                if (achievements.Count == 0)
                {
                    foreach (var achievement in AchievementSeed.All)
                    {
                        achievements.Insert(new OdbAchievement
                        {
                            Id = achievement.Id,
                            Name = achievement.Name,
                            Description = achievement.Description,
                            IconUrl = achievement.IconUrl,
                            LockedIconUrl = achievement.LockedIconUrl,
                            UnlockCondition = achievement.UnlockCondition,
                            UnlockTargetValue = achievement.UnlockTargetValue
                        });
                    }
                }

                tr.Commit();
            }).ConfigureAwait(false);
        }
        finally { _db.WriteLock.Release(); }
    }
}
