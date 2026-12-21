using Linguibuddy.Models;

namespace Linguibuddy.Interfaces;

public interface IDictionaryWordRepository
{
    Task<DictionaryWord?> GetByWordAsync(string word);
    Task AddAsync(DictionaryWord word);
    Task UpdateAsync(DictionaryWord word);
    Task<List<DictionaryWord>> GetByIdsAsync(IReadOnlyCollection<int> ids);
    Task<List<int>> GetIdsWithAudioAndPhoneticAsync();
    Task<List<int>> GetIdsWithImagesAsync();
}
