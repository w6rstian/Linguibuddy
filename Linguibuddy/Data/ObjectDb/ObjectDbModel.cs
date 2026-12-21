using BTDB.ODBLayer;
using Linguibuddy.Helpers;
using Linguibuddy.Models;

namespace Linguibuddy.Data.ObjectDb;

public class OdbIdCounters
{
    public int NextCollectionId { get; set; } = 1;
    public int NextItemId { get; set; } = 1;
    public int NextFlashcardId { get; set; } = 1;
    public int NextWordId { get; set; } = 1;
    public int NextMeaningId { get; set; } = 1;
    public int NextDefinitionId { get; set; } = 1;
    public int NextPhoneticId { get; set; } = 1;
    public int NextUserAchievementId { get; set; } = 1;
    public int NextLearningDayId { get; set; } = 1;
}

public class OdbGameResult
{
    public double BestScore { get; set; }
    public double LastScore { get; set; }
    public DateTime? LastPlayed { get; set; }
}

public class OdbGameStatistics
{
    public OdbGameResult AudioQuiz { get; set; } = new();
    public OdbGameResult ImageQuiz { get; set; } = new();
    public OdbGameResult SentenceQuiz { get; set; } = new();
    public OdbGameResult SpeakingQuiz { get; set; } = new();
    public OdbGameResult Hangman { get; set; } = new();
}

public class OdbSavedWordData
{
    public string Word { get; set; } = string.Empty;
    public string PartOfSpeech { get; set; } = string.Empty;
    public string SavedTranslation { get; set; } = string.Empty;
    public string Audio { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string Phonetic { get; set; } = string.Empty;
    public string Definition { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
    public int DefinitionId { get; set; }
}

public class OdbFlashcard
{
    public int Id { get; set; }
    public DateTime NextReviewDate { get; set; }
    public DateTime LastReviewDate { get; set; }
    public int Interval { get; set; }
    public int Repetitions { get; set; }
    public double EaseFactor { get; set; } = 2.5;
}

public class OdbAppUser
{
    [PrimaryKey(1)] public string Id { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public DifficultyLevel DifficultyLevel { get; set; }
    [SecondaryKey("Points")] public int Points { get; set; }
    public int BestLearningStreak { get; set; }
    public int LessonLength { get; set; } = 10;
    public bool RequiresAiAnalysis { get; set; } = true;
    public string? LastAiAnalysis { get; set; }
}

public class OdbWordCollection
{
    [PrimaryKey(1)] public int Id { get; set; }
    [SecondaryKey("UserId")] public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool RequiresAiAnalysis { get; set; } = true;
    public string? LastAiAnalysis { get; set; }
    public OdbGameStatistics GameStatistics { get; set; } = new();
}

public class OdbCollectionItem
{
    [PrimaryKey(1)] public int Id { get; set; }
    [SecondaryKey("CollectionId")] public int CollectionId { get; set; }
    [SecondaryKey("FlashcardId")] public int FlashcardId { get; set; }
    public int DefinitionId { get; set; }
    public DateTime AddedDate { get; set; }
    public FlashcardStage FlashcardProgress { get; set; }
    public OdbSavedWordData SavedWordData { get; set; } = new();
    public OdbFlashcard Flashcard { get; set; } = new();
}

public class OdbAchievement
{
    [PrimaryKey(1)] public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconUrl { get; set; } = string.Empty;
    public string LockedIconUrl { get; set; } = "lock_100dp_light.png";
    public AchievementUnlockType UnlockCondition { get; set; }
    public int UnlockTargetValue { get; set; }
}

public class OdbUserAchievement
{
    [PrimaryKey(1)] public int Id { get; set; }
    [SecondaryKey("AppUserId")] public string AppUserId { get; set; } = string.Empty;
    public int AchievementId { get; set; }
    public bool IsUnlocked { get; set; }
    public DateTime? UnlockDate { get; set; }
}

public class OdbUserLearningDay
{
    [PrimaryKey(1)] public int Id { get; set; }
    [SecondaryKey("UserDate", Order = 1)] public string AppUserId { get; set; } = string.Empty;
    [SecondaryKey("UserDate", Order = 2)] public long DateTicks { get; set; }
    public bool Learned { get; set; } = true;
}

public class OdbPhonetic
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Audio { get; set; } = string.Empty;
}

public class OdbDefinition
{
    public int Id { get; set; }
    public string DefinitionText { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
    public string? Translation { get; set; }
    public IList<string> Synonyms { get; set; } = new List<string>();
    public IList<string> Antonyms { get; set; } = new List<string>();
}

public class OdbMeaning
{
    public int Id { get; set; }
    public string PartOfSpeech { get; set; } = string.Empty;
    public IList<OdbDefinition> Definitions { get; set; } = new List<OdbDefinition>();
}

public class OdbDictionaryWord
{
    [PrimaryKey(1)] public int Id { get; set; }
    [SecondaryKey("Word")] public string WordLower { get; set; } = string.Empty;
    public string Word { get; set; } = string.Empty;
    public string Phonetic { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Audio { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public IList<OdbPhonetic> Phonetics { get; set; } = new List<OdbPhonetic>();
    public IList<OdbMeaning> Meanings { get; set; } = new List<OdbMeaning>();
}

public interface IAppUserRelation : IRelation<OdbAppUser>
{
    void Insert(OdbAppUser user);
    void Update(OdbAppUser user);
    OdbAppUser? FindByIdOrDefault(string id);
    IEnumerable<OdbAppUser> ListById();
}

public interface IWordCollectionRelation : IRelation<OdbWordCollection>
{
    void Insert(OdbWordCollection collection);
    void Update(OdbWordCollection collection);
    bool RemoveById(int id);
    OdbWordCollection? FindByIdOrDefault(int id);
    IEnumerable<OdbWordCollection> FindByUserId(string userId);
}

public interface ICollectionItemRelation : IRelation<OdbCollectionItem>
{
    void Insert(OdbCollectionItem item);
    void Update(OdbCollectionItem item);
    bool RemoveById(int id);
    OdbCollectionItem? FindByIdOrDefault(int id);
    IEnumerable<OdbCollectionItem> FindByCollectionId(int collectionId);
    IEnumerable<OdbCollectionItem> FindByFlashcardId(int flashcardId);
}

public interface IAchievementRelation : IRelation<OdbAchievement>
{
    void Insert(OdbAchievement achievement);
    OdbAchievement? FindByIdOrDefault(int id);
    IEnumerable<OdbAchievement> ListById();
}

public interface IUserAchievementRelation : IRelation<OdbUserAchievement>
{
    void Insert(OdbUserAchievement achievement);
    void Update(OdbUserAchievement achievement);
    IEnumerable<OdbUserAchievement> FindByAppUserId(string appUserId);
}

public interface IUserLearningDayRelation : IRelation<OdbUserLearningDay>
{
    void Insert(OdbUserLearningDay day);
    IEnumerable<OdbUserLearningDay> FindByUserDate(string appUserId);
}

public interface IDictionaryWordRelation : IRelation<OdbDictionaryWord>
{
    void Insert(OdbDictionaryWord word);
    void Update(OdbDictionaryWord word);
    OdbDictionaryWord? FindByIdOrDefault(int id);
    OdbDictionaryWord? FindByWordOrDefault(string wordLower);
    IEnumerable<OdbDictionaryWord> ListById();
}
