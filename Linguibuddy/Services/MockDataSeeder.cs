using System.Diagnostics;
using Linguibuddy.Interfaces;

namespace Linguibuddy.Services;

public class MockDataSeeder
{
    private readonly IDictionaryApiService _dictionaryApi;
    private readonly IPexelsImageService _imageApi;
    private readonly IDictionaryWordRepository _words;

    private readonly List<string> _wordsToSeed =
    [
        "apple", "dog", "cat", "car", "book", "tree", "house",
        "sun", "moon", "computer", "mountain", "ocean", "coffee",
        "bicycle"
    ];

    public MockDataSeeder(IDictionaryApiService dictionaryApi, IPexelsImageService imageApi,
        IDictionaryWordRepository words)
    {
        _dictionaryApi = dictionaryApi;
        _imageApi = imageApi;
        _words = words;
    }

    public async Task SeedAsync()
    {
        var addedOrUpdatedCount = 0;

        foreach (var wordText in _wordsToSeed)
            try
            {
                var existingWord = await _words.GetByWordAsync(wordText);

                if (existingWord == null)
                {
                    existingWord = await _dictionaryApi.GetEnglishWordAsync(wordText);
                    await Task.Delay(100);
                }

                if (existingWord != null && string.IsNullOrEmpty(existingWord.ImageUrl))
                {
                    var imageUrl = await _imageApi.GetImageUrlAsync(wordText);

                    if (!string.IsNullOrEmpty(imageUrl))
                    {
                        existingWord.ImageUrl = imageUrl;
                        await _words.UpdateAsync(existingWord);
                        addedOrUpdatedCount++;

                        Debug.WriteLine($"[SEEDER] Pobrano zdjęcie dla: {wordText}");
                        await Task.Delay(250);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SEEDER ERROR] Błąd przy słowie {wordText}: {ex.Message}");
            }

        Debug.WriteLine(addedOrUpdatedCount > 0
            ? $"[SEEDER] Zakończono. Zaktualizowano {addedOrUpdatedCount} zdjęć/słów."
            : "[SEEDER] Wszystkie słowa są aktualne.");
    }
}
