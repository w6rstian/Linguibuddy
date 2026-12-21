using Linguibuddy.Data;
using Linguibuddy.Interfaces;
using Linguibuddy.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguibuddy.Repositories;

public class EfUserAccountRepository : IUserAccountRepository
{
    private readonly DataContext _db;

    public EfUserAccountRepository(DataContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsAsync(string userId)
    {
        return _db.AppUsers.AnyAsync(au => au.Id == userId);
    }

    public async Task<AppUser?> FindAsync(string userId)
    {
        return await _db.AppUsers.FindAsync(userId);
    }

    public async Task AddAsync(AppUser user)
    {
        _db.AppUsers.Add(user);
        await _db.SaveChangesAsync();
    }

    public Task<List<Achievement>> GetAchievementsAsync()
    {
        return _db.Achievements.ToListAsync();
    }

    public Task<List<UserAchievement>> GetUserAchievementsAsync(string userId)
    {
        return _db.UserAchievements.Where(u => u.AppUserId == userId).ToListAsync();
    }

    public async Task AddUserAchievementsAsync(IEnumerable<UserAchievement> achievements)
    {
        _db.UserAchievements.AddRange(achievements);
        await _db.SaveChangesAsync();
    }
}
