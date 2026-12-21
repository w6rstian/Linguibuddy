using Linguibuddy.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Linguibuddy.Data;

public class EfDatabaseInitializer : IDatabaseInitializer
{
    private readonly DataContext _context;

    public EfDatabaseInitializer(DataContext context)
    {
        _context = context;
    }

    public async Task InitializeAsync()
    {
        await _context.Database.EnsureCreatedAsync();

        if (!await _context.Achievements.AnyAsync())
        {
            _context.Achievements.AddRange(AchievementSeed.All);
            await _context.SaveChangesAsync();
        }
    }
}
