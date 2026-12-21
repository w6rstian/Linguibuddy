using System.Diagnostics;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using Newtonsoft.Json;

namespace Linguibuddy.Services;

public class DictionaryApiService : IDictionaryApiService
{
    private readonly IDictionaryWordRepository _words;
    private readonly HttpClient _httpClient;
    private readonly IPexelsImageService _pexelsService;

    public DictionaryApiService(HttpClient httpClient, IDictionaryWordRepository words, IPexelsImageService pexelsService)
    {
        _httpClient = httpClient;
        _words = words;
        _pexelsService = pexelsService;
    }

    public async Task<DictionaryWord?> GetEnglishWordAsync(string englishWord)
    {
        if (string.IsNullOrWhiteSpace(englishWord))
            return null;

        var searchWord = englishWord.Trim().ToLower();

        try
        {
            var localWord = await _words.GetByWordAsync(searchWord);
            if (localWord != null)
            {
                Debug.WriteLine($"[CACHE] Słowo '{searchWord}' znalezione w lokalnej bazie.");
                return localWord;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[DB ERROR] Nie udało się odczytać z bazy: {ex.Message}");
        }

        try
        {
            var response = await _httpClient.GetAsync(searchWord);

            if (!response.IsSuccessStatusCode)
            {
                Debug.WriteLine($"[API ERROR] Kod: {response.StatusCode} dla słowa {searchWord}");
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var apiResponse = JsonConvert.DeserializeObject<List<DictionaryWord>>(json);
            var fetchedWord = apiResponse?.FirstOrDefault();

            if (fetchedWord != null)
            {
                var perfectMatch = fetchedWord.Phonetics
                    .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text) && !string.IsNullOrWhiteSpace(p.Audio));

                if (string.IsNullOrWhiteSpace(fetchedWord.Phonetic))
                {
                    if (perfectMatch != null)
                        fetchedWord.Phonetic = perfectMatch.Text;
                    else
                        fetchedWord.Phonetic = fetchedWord.Phonetics
                            .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text))?.Text ?? "";
                }

                fetchedWord.Audio = perfectMatch?.Audio
                                    ?? fetchedWord.Phonetics.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Audio))
                                        ?.Audio
                                    ?? "";

                try
                {
                    var imageUrl = await _pexelsService.GetImageUrlAsync(fetchedWord.Word);
                    if (!string.IsNullOrEmpty(imageUrl)) fetchedWord.ImageUrl = imageUrl;
                }
                catch (Exception imgEx)
                {
                    Debug.WriteLine($"[PEXELS ERROR] Nie udało się pobrać zdjęcia: {imgEx.Message}");
                }

                try
                {
                    await _words.AddAsync(fetchedWord);
                    Debug.WriteLine($"[API] Pobrano i zapisano słowo '{fetchedWord.Word}' do bazy.");
                }
                catch (Exception dbEx)
                {
                    Debug.WriteLine($"[DB SAVE ERROR] Nie udało się zapisać słowa: {dbEx.Message}");
                }
            }

            return fetchedWord;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[API EXCEPTION] {ex.Message}");
        }

        return null;
    }

    public async Task<List<DictionaryWord>> GetRandomWordsForGameAsync(int count = 4)
    {
        var validIds = await _words.GetIdsWithAudioAndPhoneticAsync();
        return await PickRandomAsync(validIds, count);
    }

    public async Task<List<DictionaryWord>> GetRandomWordsWithImagesAsync(int count = 4)
    {
        var validIds = await _words.GetIdsWithImagesAsync();
        return await PickRandomAsync(validIds, count);
    }

    private async Task<List<DictionaryWord>> PickRandomAsync(List<int> validIds, int count)
    {
        if (validIds.Count < count)
        {
            if (validIds.Count == 0) return [];
            count = validIds.Count;
        }

        var random = new Random();
        var selectedIds = validIds
            .OrderBy(_ => random.Next())
            .Take(count)
            .ToList();

        return await _words.GetByIdsAsync(selectedIds);
    }
}
