using Linguibuddy.Helpers;
using Linguibuddy.Interfaces;

namespace Linguibuddy.Services;

public class AchievementService : IAchievementService
{
    private readonly IAchievementRepository _achievementRepository;
    private readonly IAppUserService _appUserService;
    private readonly IAuthService _authService;

    private readonly string _currentUserId;

    public AchievementService(
        IAuthService authService,
        IAppUserService appUserService,
        IAchievementRepository achievementRepository
    )
    {
        _authService = authService;
        _currentUserId = _authService.CurrentUserId;
        _appUserService = appUserService;
        _achievementRepository = achievementRepository;
    }

    public async Task CheckAchievementsAsync()
    {
        var userAchievements = await _achievementRepository.GetUserAchievementsAsync();

        if (userAchievements == null || !userAchievements.Any()) return;

        var userPoints = await _appUserService.GetUserPointsAsync();
        var userStreak = await _appUserService.GetUserBestStreakAsync();

        foreach (var userAchievement in userAchievements)
        {
            if (userAchievement.IsUnlocked) continue;

            var correspondingAchievement = userAchievement.Achievement;
            switch (correspondingAchievement.UnlockCondition)
            {
                case AchievementUnlockType.TotalPoints:
                    if (correspondingAchievement.UnlockTargetValue <= userPoints)
                    {
                        userAchievement.IsUnlocked = true;
                        userAchievement.UnlockDate = DateTime.Today;
                    }

                    break;

                case AchievementUnlockType.LearningStreak:
                    if (correspondingAchievement.UnlockTargetValue <= userStreak)
                    {
                        userAchievement.IsUnlocked = true;
                        userAchievement.UnlockDate = DateTime.Today;
                    }

                    break;
            }
        }

        await _achievementRepository.SaveChangesAsync();
    }
}