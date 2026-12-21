using Linguibuddy.Models;

namespace Linguibuddy.Interfaces;

public interface IUserAccountRepository
{
    Task<bool> ExistsAsync(string userId);
    Task<AppUser?> FindAsync(string userId);
    Task AddAsync(AppUser user);
    Task<List<Achievement>> GetAchievementsAsync();
    Task<List<UserAchievement>> GetUserAchievementsAsync(string userId);
    Task AddUserAchievementsAsync(IEnumerable<UserAchievement> achievements);
}
