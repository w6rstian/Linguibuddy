using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Linguibuddy.Models;

public class WordCollection : ObservableObject
{
    private string _name = string.Empty;

    [Key] public int Id { get; set; }

    [Required]
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string? UserId { get; set; } = string.Empty;

    public List<CollectionItem> Items { get; set; } = [];

    // Audio Quiz
    public double AudioBestScore { get; set; }
    public double AudioLastScore { get; set; }
    public DateTime? AudioLastPlayed { get; set; }

    // Image Quiz
    public double ImageBestScore { get; set; }
    public double ImageLastScore { get; set; }
    public DateTime? ImageLastPlayed { get; set; }

    // Sentence Quiz
    public double SentenceBestScore { get; set; }
    public double SentenceLastScore { get; set; }
    public DateTime? SentenceLastPlayed { get; set; }

    // Speaking Quiz
    public double SpeakingBestScore { get; set; }
    public double SpeakingLastScore { get; set; }
    public DateTime? SpeakingLastPlayed { get; set; }

    // Hangman
    public double HangmanBestScore { get; set; }
    public double HangmanLastScore { get; set; }
    public DateTime? HangmanLastPlayed { get; set; }

    // Analiza AI
    public bool RequiresAiAnalysis { get; set; } = true;
    public string? LastAiAnalysis { get; set; }

    /// <summary>
    ///     JSON document used by PostgreSQL. SQLite keeps the flat score columns.
    /// </summary>
    public GameStatistics GameStatistics { get; set; } = new();
}