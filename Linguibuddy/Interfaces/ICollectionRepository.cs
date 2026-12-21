using Linguibuddy.Models;

namespace Linguibuddy.Interfaces;

public interface ICollectionRepository
{
    Task<List<WordCollection>> GetUserCollectionsAsync(string userId);
    Task<WordCollection?> GetCollectionAsync(int id);
    Task AddCollectionAsync(WordCollection collection);
    Task UpdateCollectionAsync(WordCollection collection);
    Task DeleteCollectionAsync(WordCollection collection);
    Task<List<CollectionItem>> GetItemsAsync(int collectionId);
    Task<List<CollectionItem>> GetDueItemsAsync(int collectionId, DateTime utcNow);
    Task UpdateFlashcardAsync(Flashcard flashcard);
    Task<bool> ItemExistsAsync(int collectionId, string word, string partOfSpeech, string definition);
    Task AddItemAsync(CollectionItem item);
    Task DeleteItemAsync(CollectionItem item);
}
