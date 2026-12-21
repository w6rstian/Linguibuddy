using Linguibuddy.Helpers;
using Linguibuddy.Models;

namespace Linguibuddy.Data.ObjectDb;

internal static class ObjectDbMapper
{
    public static AppUser ToModel(OdbAppUser user) => new()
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

    public static OdbAppUser ToEntity(AppUser user) => new()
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

    public static WordCollection ToModel(OdbWordCollection collection)
    {
        var model = new WordCollection
        {
            Id = collection.Id,
            Name = collection.Name,
            UserId = collection.UserId,
            RequiresAiAnalysis = collection.RequiresAiAnalysis,
            LastAiAnalysis = collection.LastAiAnalysis
        };
        Apply(collection.GameStatistics, model);
        return model;
    }

    public static OdbWordCollection ToEntity(WordCollection collection) => new()
    {
        Id = collection.Id,
        Name = collection.Name,
        UserId = collection.UserId ?? string.Empty,
        RequiresAiAnalysis = collection.RequiresAiAnalysis,
        LastAiAnalysis = collection.LastAiAnalysis,
        GameStatistics = ToEntity(GameStatistics.From(collection))
    };

    public static CollectionItem ToModel(OdbCollectionItem item)
    {
        var model = new CollectionItem
        {
            Id = item.Id,
            CollectionId = item.CollectionId,
            DefinitionId = item.DefinitionId,
            AddedDate = item.AddedDate,
            FlashcardStage = item.FlashcardProgress,
            Word = item.SavedWordData.Word,
            PartOfSpeech = item.SavedWordData.PartOfSpeech,
            SavedTranslation = item.SavedWordData.SavedTranslation,
            Audio = item.SavedWordData.Audio,
            ImageUrl = item.SavedWordData.ImageUrl,
            Phonetic = item.SavedWordData.Phonetic,
            Definition = item.SavedWordData.Definition,
            Example = item.SavedWordData.Example,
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
        return model;
    }

    public static OdbCollectionItem ToEntity(CollectionItem item)
    {
        var flashcard = item.FlashcardProgress ?? new Flashcard();
        return new OdbCollectionItem
        {
            Id = item.Id,
            CollectionId = item.CollectionId,
            FlashcardId = flashcard.Id,
            DefinitionId = item.DefinitionId,
            AddedDate = item.AddedDate,
            FlashcardProgress = StageFor(flashcard),
            SavedWordData = new OdbSavedWordData
            {
                Word = item.Word,
                PartOfSpeech = item.PartOfSpeech,
                SavedTranslation = item.SavedTranslation,
                Audio = item.Audio,
                ImageUrl = item.ImageUrl,
                Phonetic = item.Phonetic,
                Definition = item.Definition,
                Example = item.Example,
                DefinitionId = item.DefinitionId
            },
            Flashcard = new OdbFlashcard
            {
                Id = flashcard.Id,
                NextReviewDate = flashcard.NextReviewDate,
                LastReviewDate = flashcard.LastReviewDate,
                Interval = flashcard.Interval,
                Repetitions = flashcard.Repetitions,
                EaseFactor = flashcard.EaseFactor
            }
        };
    }

    public static Achievement ToModel(OdbAchievement achievement) => new()
    {
        Id = achievement.Id,
        Name = achievement.Name,
        Description = achievement.Description,
        IconUrl = achievement.IconUrl,
        LockedIconUrl = achievement.LockedIconUrl,
        UnlockCondition = achievement.UnlockCondition,
        UnlockTargetValue = achievement.UnlockTargetValue
    };

    public static DictionaryWord ToModel(OdbDictionaryWord word) => new()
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
                Synonyms = d.Synonyms.ToList(),
                Antonyms = d.Antonyms.ToList()
            }).ToList()
        }).ToList()
    };

    public static OdbDictionaryWord ToEntity(DictionaryWord word) => new()
    {
        Id = word.Id,
        Word = word.Word,
        WordLower = word.Word.Trim().ToLowerInvariant(),
        Phonetic = word.Phonetic ?? string.Empty,
        Origin = word.Origin ?? string.Empty,
        Audio = word.Audio ?? string.Empty,
        ImageUrl = word.ImageUrl ?? string.Empty,
        Phonetics = word.Phonetics.Select(p => new OdbPhonetic { Id = p.Id, Text = p.Text, Audio = p.Audio }).ToList(),
        Meanings = word.Meanings.Select(m => new OdbMeaning
        {
            Id = m.Id,
            PartOfSpeech = m.PartOfSpeech,
            Definitions = m.Definitions.Select(d => new OdbDefinition
            {
                Id = d.Id,
                DefinitionText = d.DefinitionText,
                Example = d.Example,
                Translation = d.Translation,
                Synonyms = d.Synonyms.ToList(),
                Antonyms = d.Antonyms.ToList()
            }).ToList()
        }).ToList()
    };

    public static FlashcardStage StageFor(Flashcard flashcard)
    {
        if (flashcard.Repetitions <= 0) return FlashcardStage.New;
        if (flashcard.Interval < 7) return FlashcardStage.Learning;
        if (flashcard.Interval < 21) return FlashcardStage.Review;
        return FlashcardStage.Mastered;
    }

    private static OdbGameStatistics ToEntity(GameStatistics statistics) => new()
    {
        AudioQuiz = ToEntity(statistics.AudioQuiz),
        ImageQuiz = ToEntity(statistics.ImageQuiz),
        SentenceQuiz = ToEntity(statistics.SentenceQuiz),
        SpeakingQuiz = ToEntity(statistics.SpeakingQuiz),
        Hangman = ToEntity(statistics.Hangman)
    };

    private static OdbGameResult ToEntity(GameResult result) => new()
    {
        BestScore = result.BestScore,
        LastScore = result.LastScore,
        LastPlayed = result.LastPlayed
    };

    private static void Apply(OdbGameStatistics? statistics, WordCollection collection)
    {
        if (statistics == null) return;
        collection.AudioBestScore = statistics.AudioQuiz.BestScore;
        collection.AudioLastScore = statistics.AudioQuiz.LastScore;
        collection.AudioLastPlayed = statistics.AudioQuiz.LastPlayed;
        collection.ImageBestScore = statistics.ImageQuiz.BestScore;
        collection.ImageLastScore = statistics.ImageQuiz.LastScore;
        collection.ImageLastPlayed = statistics.ImageQuiz.LastPlayed;
        collection.SentenceBestScore = statistics.SentenceQuiz.BestScore;
        collection.SentenceLastScore = statistics.SentenceQuiz.LastScore;
        collection.SentenceLastPlayed = statistics.SentenceQuiz.LastPlayed;
        collection.SpeakingBestScore = statistics.SpeakingQuiz.BestScore;
        collection.SpeakingLastScore = statistics.SpeakingQuiz.LastScore;
        collection.SpeakingLastPlayed = statistics.SpeakingQuiz.LastPlayed;
        collection.HangmanBestScore = statistics.Hangman.BestScore;
        collection.HangmanLastScore = statistics.Hangman.LastScore;
        collection.HangmanLastPlayed = statistics.Hangman.LastPlayed;
    }
}
