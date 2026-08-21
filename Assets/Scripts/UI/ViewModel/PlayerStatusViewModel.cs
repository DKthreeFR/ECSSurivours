using System;

// 玩家常驻 HUD 的显示数据。
// ViewModel 不查询 ECS，只保存 Bridge 转换后的数据，并通知 View 刷新。
public sealed class PlayerStatusViewModel : UiViewModelBase
{
    public float CurrentHealth { get; private set; }
    public float MaxHealth { get; private set; }
    public float Experience { get; private set; }
    public float NextLevelExperience { get; private set; }
    public int Level { get; private set; } = 1;
    public int Gold { get; private set; }

    // 血条和经验条直接使用 0-1 的比例，避免 View 了解游戏数值规则。
    public float HealthRatio => MaxHealth <= 0f
        ? 0f
        : Clamp01(CurrentHealth / MaxHealth);

    public float ExperienceRatio => NextLevelExperience <= 0f
        ? 0f
        : Clamp01(Experience / NextLevelExperience);

    // Bridge 每帧把 ECS 当前值提交到 ViewModel。
    // 只有数据真的发生变化时才通知 View，减少不必要的 UI 刷新。
    public void SetState(
        float currentHealth,
        float maxHealth,
        float experience,
        float nextLevelExperience,
        int level,
        int gold)
    {
        maxHealth = Math.Max(0f, maxHealth);
        currentHealth = Clamp(currentHealth, 0f, maxHealth);
        experience = Math.Max(0f, experience);
        nextLevelExperience = Math.Max(0f, nextLevelExperience);
        level = Math.Max(1, level);
        gold = Math.Max(0, gold);

        var changed = !Approximately(CurrentHealth, currentHealth) ||
                      !Approximately(MaxHealth, maxHealth) ||
                      !Approximately(Experience, experience) ||
                      !Approximately(NextLevelExperience, nextLevelExperience) ||
                      Level != level ||
                      Gold != gold;

        //是否有发生变化
        if (!changed)
        {
            return;
        }

        CurrentHealth = currentHealth;
        MaxHealth = maxHealth;
        Experience = experience;
        NextLevelExperience = nextLevelExperience;
        Level = level;
        Gold = gold;

        // 空属性名表示多个显示属性一起更新，View 会统一刷新一次。
        NotifyPropertyChanged(string.Empty);
    }

    private static float Clamp(float value, float min, float max)
    {
        return Math.Max(min, Math.Min(max, value));
    }

    private static float Clamp01(float value)
    {
        return Clamp(value, 0f, 1f);
    }
    //检测变化幅度是否大于0.0001 有就是有变化
    private static bool Approximately(float left, float right)
    {
        return Math.Abs(left - right) < 0.0001f;
    }
}
