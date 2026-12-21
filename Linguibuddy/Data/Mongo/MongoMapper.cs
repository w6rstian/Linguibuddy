using Linguibuddy.Helpers;
using Linguibuddy.Models;

namespace Linguibuddy.Data.Mongo;

internal static class MongoMapper
{
    public static AppUser ToModel(MongoAppUser user) => new()
    {
        Id = user.Id,
        UserName = user.UserName,
        DifficultyLevel = user.DifficultyLevel,
        Points = user.Points,
        BestLearningStreak = user.BestLearningStreak,
        LessonLength = user.LessonLength == 0 ? 10 : user.LessonLength,
        RequiresAiAnalysis = user.RequiresAiAnalysis,
        LastAiAnalysis = user.LastAiAnalysis
    };

    public static MongoAppUser ToDocument(AppUser user) => new()
    {
        Id = user.Id,
        UserName = user.UserName,
        DifficultyLevel = user.DifficultyLevel,
        Points = user.Points,
        BestLearningStreak = user.BestLearningStreak,
        LessonLength = user.LessonLength,
        RequiresAiAnalysis = user.RequiresAiAnalysis,
        LastAiAnalysis = user.LastAiAnalysis
    };

    public static WordCollection ToModel(MongoWordCollection collection)
    {
        var model = new WordCollection
        {
            Id = collection.Id,
            Name = collection.Name,
            UserId = collection.UserId,
            RequiresAiAnalysis = collection.RequiresAiAnalysis,
            LastAiAnalysis = collection.LastAiAnalysis,
            GameStatistics = collection.GameStatistics ?? new GameStatistics()
        };
        model.GameStatistics.ApplyTo(model);
        return model;
    }

    public static MongoWordCollection ToDocument(WordCollection collection) => new()
    {
        Id = collection.Id,
        Name = collection.Name,
        UserId = collection.UserId,
        RequiresAiAnalysis = collection.RequiresAiAnalysis,
        LastAiAnalysis = collection.LastAiAnalysis,
        GameStatistics = GameStatistics.From(collection)
    };

    public static CollectionItem ToModel(MongoCollectionItem item)
    {
        var model = new CollectionItem
        {
            Id = item.Id,
            CollectionId = item.CollectionId,
            DefinitionId = item.DefinitionId,
            AddedDate = item.AddedDate,
            FlashcardStage = item.FlashcardProgress,
            SavedWordData = item.SavedWordData ?? new SavedWordData(),
            FlashcardProgress = new Flashcard
            {
                Id = item.Flashcard.Id,
                CollectionItemId = item.Id,
                NextReviewDate = item.Flashcard.NextReviewDate,
                LastReviewDate = item.Flashcard.LastReviewDate,
                Interval = item.Flashcard.Interval,
                Repetitions = item.Flashcard.Repetitions,
                EaseFactor = item.Flashcard.EaseFactor
            }
        };
        model.SavedWordData.ApplyTo(model);
        return model;
    }

    public static FlashcardStage StageFor(Flashcard flashcard)
    {
        if (flashcard.Repetitions <= 0) return FlashcardStage.New;
        if (flashcard.Interval < 7) return FlashcardStage.Learning;
        if (flashcard.Interval < 21) return FlashcardStage.Review;
        return FlashcardStage.Mastered;
    }

    public static Achievement ToModel(MongoAchievement achievement) => new()
    {
        Id = achievement.Id,
        Name = achievement.Name,
        Description = achievement.Description,
        IconUrl = achievement.IconUrl,
        LockedIconUrl = achievement.LockedIconUrl,
        UnlockCondition = achievement.UnlockCondition,
        UnlockTargetValue = achievement.UnlockTargetValue
    };

    public static DictionaryWord ToModel(MongoDictionaryWord word) => new()
    {
        Id = word.Id,
        Word = word.Word,
        Phonetic = word.Phonetic,
        Origin = word.Origin,
        Audio = word.Audio,
        ImageUrl = word.ImageUrl,
        Phonetics = word.Phonetics.Select(p => new Phonetic
        {
            Id = p.Id,
            DictionaryWordId = word.Id,
            Text = p.Text,
            Audio = p.Audio
        }).ToList(),
        Meanings = word.Meanings.Select(m => new Meaning
        {
            Id = m.Id,
            DictionaryWordId = word.Id,
            PartOfSpeech = m.PartOfSpeech,
            Definitions = m.Definitions.Select(d => new Definition
            {
                Id = d.Id,
                MeaningId = m.Id,
                DefinitionText = d.DefinitionText,
                Example = d.Example,
                Translation = d.Translation,
                Synonyms = d.Synonyms ?? [],
                Antonyms = d.Antonyms ?? []
            }).ToList()
        }).ToList()
    };

    public static MongoDictionaryWord ToDocument(DictionaryWord word) => new()
    {
        Id = word.Id,
        Word = word.Word,
        WordLower = word.Word.Trim().ToLowerInvariant(),
        Phonetic = word.Phonetic ?? string.Empty,
        Origin = word.Origin ?? string.Empty,
        Audio = word.Audio ?? string.Empty,
        ImageUrl = word.ImageUrl ?? string.Empty,
        Phonetics = word.Phonetics.Select(p => new MongoPhonetic
        {
            Id = p.Id,
            Text = p.Text,
            Audio = p.Audio
        }).ToList(),
        Meanings = word.Meanings.Select(m => new MongoMeaning
        {
            Id = m.Id,
            PartOfSpeech = m.PartOfSpeech,
            Definitions = m.Definitions.Select(d => new MongoDefinition
            {
                Id = d.Id,
                DefinitionText = d.DefinitionText,
                Example = d.Example,
                Translation = d.Translation,
                Synonyms = d.Synonyms ?? [],
                Antonyms = d.Antonyms ?? []
            }).ToList()
        }).ToList()
    };
}
