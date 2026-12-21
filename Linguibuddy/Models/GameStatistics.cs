namespace Linguibuddy.Models;

public class GameResult
{
    public double BestScore { get; set; }
    public double LastScore { get; set; }
    public DateTime? LastPlayed { get; set; }
}

public class GameStatistics
{
    public GameResult AudioQuiz { get; set; } = new();
    public GameResult ImageQuiz { get; set; } = new();
    public GameResult SentenceQuiz { get; set; } = new();
    public GameResult SpeakingQuiz { get; set; } = new();
    public GameResult Hangman { get; set; } = new();

    public static GameStatistics From(WordCollection collection) => new()
    {
        AudioQuiz = new GameResult
        {
            BestScore = collection.AudioBestScore,
            LastScore = collection.AudioLastScore,
            LastPlayed = collection.AudioLastPlayed
        },
        ImageQuiz = new GameResult
        {
            BestScore = collection.ImageBestScore,
            LastScore = collection.ImageLastScore,
            LastPlayed = collection.ImageLastPlayed
        },
        SentenceQuiz = new GameResult
        {
            BestScore = collection.SentenceBestScore,
            LastScore = collection.SentenceLastScore,
            LastPlayed = collection.SentenceLastPlayed
        },
        SpeakingQuiz = new GameResult
        {
            BestScore = collection.SpeakingBestScore,
            LastScore = collection.SpeakingLastScore,
            LastPlayed = collection.SpeakingLastPlayed
        },
        Hangman = new GameResult
        {
            BestScore = collection.HangmanBestScore,
            LastScore = collection.HangmanLastScore,
            LastPlayed = collection.HangmanLastPlayed
        }
    };

    public void ApplyTo(WordCollection collection)
    {
        collection.AudioBestScore = AudioQuiz.BestScore;
        collection.AudioLastScore = AudioQuiz.LastScore;
        collection.AudioLastPlayed = AudioQuiz.LastPlayed;
        collection.ImageBestScore = ImageQuiz.BestScore;
        collection.ImageLastScore = ImageQuiz.LastScore;
        collection.ImageLastPlayed = ImageQuiz.LastPlayed;
        collection.SentenceBestScore = SentenceQuiz.BestScore;
        collection.SentenceLastScore = SentenceQuiz.LastScore;
        collection.SentenceLastPlayed = SentenceQuiz.LastPlayed;
        collection.SpeakingBestScore = SpeakingQuiz.BestScore;
        collection.SpeakingLastScore = SpeakingQuiz.LastScore;
        collection.SpeakingLastPlayed = SpeakingQuiz.LastPlayed;
        collection.HangmanBestScore = Hangman.BestScore;
        collection.HangmanLastScore = Hangman.LastScore;
        collection.HangmanLastPlayed = Hangman.LastPlayed;
    }
}

public class SavedWordData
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

    public static SavedWordData From(CollectionItem item) => new()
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
    };

    public void ApplyTo(CollectionItem item)
    {
        item.Word = Word;
        item.PartOfSpeech = PartOfSpeech;
        item.SavedTranslation = SavedTranslation;
        item.Audio = Audio;
        item.ImageUrl = ImageUrl;
        item.Phonetic = Phonetic;
        item.Definition = Definition;
        item.Example = Example;
        item.DefinitionId = DefinitionId;
    }
}
