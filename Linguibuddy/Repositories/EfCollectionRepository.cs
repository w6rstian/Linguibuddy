using Linguibuddy.Data;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguibuddy.Repositories;

public class EfCollectionRepository : ICollectionRepository
{
    private readonly DataContext _context;

    public EfCollectionRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<List<WordCollection>> GetUserCollectionsAsync(string userId)
    {
        var collections = await _context.WordCollections
            .Where(c => c.UserId == userId)
            .Include(c => c.Items)
            .ToListAsync();
        Hydrate(collections);
        return collections;
    }

    public async Task<WordCollection?> GetCollectionAsync(int id)
    {
        var collection = await _context.WordCollections
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (collection != null)
            Hydrate([collection]);
        return collection;
    }

    public async Task AddCollectionAsync(WordCollection collection)
    {
        _context.WordCollections.Add(collection);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateCollectionAsync(WordCollection collection)
    {
        var tracked = await _context.WordCollections.FindAsync(collection.Id);
        if (tracked == null)
        {
            _context.WordCollections.Update(collection);
        }
        else if (!ReferenceEquals(tracked, collection))
        {
            _context.Entry(tracked).CurrentValues.SetValues(collection);
            tracked.GameStatistics = GameStatistics.From(collection);
        }
        else
        {
            _context.WordCollections.Update(collection);
        }

        await _context.SaveChangesAsync();
    }

    public async Task DeleteCollectionAsync(WordCollection collection)
    {
        var tracked = await _context.WordCollections
            .Include(c => c.Items)
            .ThenInclude(i => i.FlashcardProgress)
            .FirstOrDefaultAsync(c => c.Id == collection.Id);

        if (tracked == null) return;

        foreach (var item in tracked.Items)
        {
            if (item.FlashcardProgress != null)
                _context.Flashcards.Remove(item.FlashcardProgress);
        }

        _context.WordCollections.Remove(tracked);
        await _context.SaveChangesAsync();
    }

    public async Task<List<CollectionItem>> GetItemsAsync(int collectionId)
    {
        var items = await _context.CollectionItems
            .Include(i => i.FlashcardProgress)
            .Where(i => i.CollectionId == collectionId)
            .OrderBy(i => i.AddedDate)
            .ToListAsync();
        Hydrate(items);
        return items;
    }

    public async Task<List<CollectionItem>> GetDueItemsAsync(int collectionId, DateTime utcNow)
    {
        var items = await _context.CollectionItems
            .Include(i => i.FlashcardProgress)
            .Where(i => i.CollectionId == collectionId
                        && i.FlashcardProgress != null
                        && i.FlashcardProgress.NextReviewDate <= utcNow)
            .OrderBy(i => i.FlashcardProgress!.NextReviewDate)
            .ToListAsync();
        Hydrate(items);
        return items;
    }

    public async Task UpdateFlashcardAsync(Flashcard flashcard)
    {
        var tracked = await _context.Flashcards.FindAsync(flashcard.Id);
        if (tracked == null)
            _context.Flashcards.Update(flashcard);
        else if (!ReferenceEquals(tracked, flashcard))
            _context.Entry(tracked).CurrentValues.SetValues(flashcard);

        await _context.SaveChangesAsync();
    }

    public async Task<bool> ItemExistsAsync(int collectionId, string word, string partOfSpeech, string definition)
    {
        if (_context.Database.IsNpgsql())
        {
            var items = await _context.CollectionItems
                .Where(i => i.CollectionId == collectionId)
                .ToListAsync();
            Hydrate(items);
            return items.Any(i =>
                i.Word.Equals(word, StringComparison.OrdinalIgnoreCase) &&
                i.PartOfSpeech == partOfSpeech &&
                i.Definition == definition);
        }

        var lowered = word.ToLower();
        return await _context.CollectionItems.AnyAsync(i =>
            i.CollectionId == collectionId &&
            i.Word.ToLower() == lowered &&
            i.PartOfSpeech == partOfSpeech &&
            i.Definition == definition);
    }

    public async Task AddItemAsync(CollectionItem item)
    {
        _context.CollectionItems.Add(item);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteItemAsync(CollectionItem item)
    {
        var tracked = await _context.CollectionItems
            .Include(i => i.FlashcardProgress)
            .FirstOrDefaultAsync(i => i.Id == item.Id);
        if (tracked == null) return;

        if (tracked.FlashcardProgress != null)
            _context.Flashcards.Remove(tracked.FlashcardProgress);

        _context.CollectionItems.Remove(tracked);
        await _context.SaveChangesAsync();
    }

    private void Hydrate(IEnumerable<WordCollection> collections)
    {
        if (!_context.Database.IsNpgsql()) return;
        foreach (var collection in collections)
            collection.GameStatistics?.ApplyTo(collection);
    }

    private void Hydrate(IEnumerable<CollectionItem> items)
    {
        if (!_context.Database.IsNpgsql()) return;
        foreach (var item in items)
            item.SavedWordData?.ApplyTo(item);
    }
}
