using Linguibuddy.Interfaces;
using Linguibuddy.Models;

namespace Linguibuddy.Services;

public class CollectionService : ICollectionService
{
    private readonly IAuthService _authService;
    private readonly ICollectionRepository _collections;

    public CollectionService(ICollectionRepository collections, IAuthService authService)
    {
        _collections = collections;
        _authService = authService;
    }

    public Task<List<WordCollection>> GetUserCollectionsAsync()
    {
        return _collections.GetUserCollectionsAsync(GetUserId());
    }

    public Task<WordCollection?> GetCollection(int id)
    {
        return _collections.GetCollectionAsync(id);
    }

    public async Task CreateCollectionAsync(string name)
    {
        var userId = GetUserId();
        await _collections.AddCollectionAsync(new WordCollection { Name = name, UserId = userId });
    }

    public Task UpdateCollectionAsync(WordCollection collection)
    {
        return _collections.UpdateCollectionAsync(collection);
    }

    public Task DeleteCollectionAsync(WordCollection collection)
    {
        return _collections.DeleteCollectionAsync(collection);
    }

    public async Task RenameCollectionAsync(WordCollection collection, string newName)
    {
        collection.Name = newName;
        await UpdateCollectionAsync(collection);
    }

    public Task<List<CollectionItem>> GetItemsForLearning(int collectionId)
    {
        return _collections.GetItemsAsync(collectionId);
    }

    public Task<List<CollectionItem>> GetItemsDueForLearning(int collectionId)
    {
        return _collections.GetDueItemsAsync(collectionId, DateTime.UtcNow);
    }

    public Task UpdateFlashcardProgress(Flashcard flashcard)
    {
        return _collections.UpdateFlashcardAsync(flashcard);
    }

    public async Task<bool> AddCollectionItemFromDtoAsync(int collectionId, FlashcardCreationDto dto)
    {
        var exists = await _collections.ItemExistsAsync(collectionId, dto.Word, dto.PartOfSpeech, dto.Definition);
        if (exists)
            return false;

        var newItem = new CollectionItem
        {
            CollectionId = collectionId,
            Word = dto.Word,
            Phonetic = dto.Phonetic,
            Audio = dto.Audio,
            ImageUrl = dto.ImageUrl,
            PartOfSpeech = dto.PartOfSpeech,
            Definition = dto.Definition,
            Example = dto.Example,
            SavedTranslation = dto.Translation,
            AddedDate = DateTime.UtcNow,
            FlashcardProgress = new Flashcard
            {
                NextReviewDate = DateTime.UtcNow,
                Interval = 0,
                Repetitions = 0,
                EaseFactor = 2.5
            }
        };

        await _collections.AddItemAsync(newItem);

        var collection = await _collections.GetCollectionAsync(collectionId);
        if (collection != null)
        {
            collection.RequiresAiAnalysis = true;
            await _collections.UpdateCollectionAsync(collection);
        }

        return true;
    }

    public Task DeleteCollectionItemAsync(CollectionItem item)
    {
        return _collections.DeleteItemAsync(item);
    }

    private string GetUserId()
    {
        var uid = _authService.CurrentUserId;
        if (string.IsNullOrEmpty(uid))
            throw new UnauthorizedAccessException("Użytkownik nie jest zalogowany.");
        return uid;
    }
}
