using Linguibuddy.Helpers;
using Linguibuddy.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Linguibuddy.Data.Mongo;

public class MongoCounter
{
    [BsonId] public string Id { get; set; } = string.Empty;
    public int Seq { get; set; }
}

public class MongoAppUser
{
    [BsonId] public string Id { get; set; } = string.Empty;
    public string? UserName { get; set; }
    [BsonRepresentation(BsonType.String)] public DifficultyLevel DifficultyLevel { get; set; }
    public int Points { get; set; }
    public int BestLearningStreak { get; set; }
    public int LessonLength { get; set; } = 10;
    public bool RequiresAiAnalysis { get; set; } = true;
    public string? LastAiAnalysis { get; set; }
}

public class MongoWordCollection
{
    [BsonId] public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? UserId { get; set; }
    public bool RequiresAiAnalysis { get; set; } = true;
    public string? LastAiAnalysis { get; set; }
    public GameStatistics GameStatistics { get; set; } = new();
}

public class MongoFlashcard
{
    public int Id { get; set; }
    public DateTime NextReviewDate { get; set; }
    public DateTime LastReviewDate { get; set; }
    public int Interval { get; set; }
    public int Repetitions { get; set; }
    public double EaseFactor { get; set; } = 2.5;
}

public class MongoCollectionItem
{
    [BsonId] public int Id { get; set; }
    public int CollectionId { get; set; }
    public int DefinitionId { get; set; }
    public DateTime AddedDate { get; set; }
    [BsonRepresentation(BsonType.String)] public FlashcardStage FlashcardProgress { get; set; }
    public MongoFlashcard Flashcard { get; set; } = new();
    public SavedWordData SavedWordData { get; set; } = new();
}

public class MongoAchievement
{
    [BsonId] public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconUrl { get; set; } = string.Empty;
    public string LockedIconUrl { get; set; } = "lock_100dp_light.png";
    [BsonRepresentation(BsonType.String)] public AchievementUnlockType UnlockCondition { get; set; }
    public int UnlockTargetValue { get; set; }
}

public class MongoUserAchievement
{
    [BsonId] public int Id { get; set; }
    public string AppUserId { get; set; } = string.Empty;
    public int AchievementId { get; set; }
    public bool IsUnlocked { get; set; }
    public DateTime? UnlockDate { get; set; }
}

public class MongoUserLearningDay
{
    [BsonId] public int Id { get; set; }
    public string AppUserId { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public bool Learned { get; set; } = true;
}

public class MongoPhonetic
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Audio { get; set; } = string.Empty;
}

public class MongoDefinition
{
    public int Id { get; set; }
    public string DefinitionText { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
    public string? Translation { get; set; }
    public List<string> Synonyms { get; set; } = [];
    public List<string> Antonyms { get; set; } = [];
}

public class MongoMeaning
{
    public int Id { get; set; }
    public string PartOfSpeech { get; set; } = string.Empty;
    public List<MongoDefinition> Definitions { get; set; } = [];
}

public class MongoDictionaryWord
{
    [BsonId] public int Id { get; set; }
    public string Word { get; set; } = string.Empty;
    public string WordLower { get; set; } = string.Empty;
    public string Phonetic { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Audio { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public List<MongoPhonetic> Phonetics { get; set; } = [];
    public List<MongoMeaning> Meanings { get; set; } = [];
}
