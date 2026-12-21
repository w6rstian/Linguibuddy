using Linguibuddy.Helpers;
using Linguibuddy.Models;

namespace Linguibuddy.Data;

public static class AchievementSeed
{
    public static Achievement[] All { get; } =
    [
        Create(10, "Achievement10Name", "Achievement10Description", AchievementUnlockType.TotalPoints, 100),
        Create(11, "Achievement11Name", "Achievement11Description", AchievementUnlockType.TotalPoints, 500),
        Create(12, "Achievement12Name", "Achievement12Description", AchievementUnlockType.TotalPoints, 1000),
        Create(13, "Achievement13Name", "Achievement13Description", AchievementUnlockType.TotalPoints, 2500),
        Create(14, "Achievement14Name", "Achievement14Description", AchievementUnlockType.TotalPoints, 5000),
        Create(15, "Achievement15Name", "Achievement15Description", AchievementUnlockType.TotalPoints, 10000),
        Create(20, "Achievement20Name", "Achievement20Description", AchievementUnlockType.LearningStreak, 3),
        Create(21, "Achievement21Name", "Achievement21Description", AchievementUnlockType.LearningStreak, 7),
        Create(22, "Achievement22Name", "Achievement22Description", AchievementUnlockType.LearningStreak, 14),
        Create(23, "Achievement23Name", "Achievement23Description", AchievementUnlockType.LearningStreak, 30)
    ];

    private static Achievement Create(int id, string name, string description, AchievementUnlockType condition, int target)
        => new()
        {
            Id = id,
            Name = name,
            Description = description,
            IconUrl = "trophy_100dp_light.png",
            LockedIconUrl = "lock_100dp_light.png",
            UnlockCondition = condition,
            UnlockTargetValue = target
        };
}
