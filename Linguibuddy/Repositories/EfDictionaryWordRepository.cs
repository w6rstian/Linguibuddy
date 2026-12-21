using Linguibuddy.Data;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguibuddy.Repositories;

public class EfDictionaryWordRepository : IDictionaryWordRepository
{
    private readonly DataContext _context;

    public EfDictionaryWordRepository(DataContext context)
    {
        _context = context;
    }

    public async Task<DictionaryWord?> GetByWordAsync(string word)
    {
        var search = word.Trim().ToLower();
        return await _context.DictionaryWords
            .Include(w => w.Phonetics)
            .Include(w => w.Meanings)
            .ThenInclude(m => m.Definitions)
            .FirstOrDefaultAsync(w => w.Word.ToLower() == search);
    }

    public async Task AddAsync(DictionaryWord word)
    {
        _context.DictionaryWords.Add(word);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(DictionaryWord word)
    {
        var tracked = await _context.DictionaryWords.FindAsync(word.Id);
        if (tracked == null)
            _context.DictionaryWords.Update(word);
        else if (!ReferenceEquals(tracked, word))
            tracked.ImageUrl = word.ImageUrl;

        await _context.SaveChangesAsync();
    }

    public async Task<List<DictionaryWord>> GetByIdsAsync(IReadOnlyCollection<int> ids)
    {
        return await _context.DictionaryWords
            .Where(w => ids.Contains(w.Id))
            .ToListAsync();
    }

    public async Task<List<int>> GetIdsWithAudioAndPhoneticAsync()
    {
        return await _context.DictionaryWords
            .Where(w => !string.IsNullOrEmpty(w.Audio) && !string.IsNullOrEmpty(w.Phonetic))
            .Select(w => w.Id)
            .ToListAsync();
    }

    public async Task<List<int>> GetIdsWithImagesAsync()
    {
        return await _context.DictionaryWords
            .Where(w => !string.IsNullOrEmpty(w.Audio)
                        && !string.IsNullOrEmpty(w.Phonetic)
                        && !string.IsNullOrEmpty(w.ImageUrl))
            .Select(w => w.Id)
            .ToListAsync();
    }
}
