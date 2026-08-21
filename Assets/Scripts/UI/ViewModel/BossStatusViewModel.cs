using System;

// Boss 血条的显示数据。
// ViewModel 不查询 ECS，只保存 Bridge 转换后的 Boss 名称和生命值。
public sealed class BossStatusViewModel : UiViewModelBase
{
    public string BossName { get; private set; } = string.Empty;
    public float CurrentHealth { get; private set; }
    public float MaxHealth { get; private set; }

    // View 直接使用 0-1 的比例设置 Image.fillAmount。
    public float HealthRatio => MaxHealth <= 0f
        ? 0f
        : Clamp01(CurrentHealth / MaxHealth);

    // 显示一个存活 Boss 的最新状态。
    public void ShowBoss(string bossName, float currentHealth, float maxHealth)
    {
        bossName ??= string.Empty;
        maxHealth = Math.Max(0f, maxHealth);
        currentHealth = Clamp(currentHealth, 0f, maxHealth);

        var changed = !string.Equals(BossName, bossName, StringComparison.Ordinal) ||
                      !Approximately(CurrentHealth, currentHealth) ||
                      !Approximately(MaxHealth, maxHealth) ||
                      !IsVisible;

        if (!changed)
        {
            return;
        }

        BossName = bossName;
        CurrentHealth = currentHealth;
        MaxHealth = maxHealth;
        Show();

        // 名称、血量和可见状态一起变化时统一刷新 View。
        NotifyPropertyChanged(string.Empty);
    }

    // 没有存活 Boss 时隐藏血条。
    public void HideBoss()
    {
        var changed = IsVisible ||
                      !string.IsNullOrEmpty(BossName) ||
                      !Approximately(CurrentHealth, 0f) ||
                      !Approximately(MaxHealth, 0f);

        if (!changed)
        {
            return;
        }

        BossName = string.Empty;
        CurrentHealth = 0f;
        MaxHealth = 0f;
        Hide();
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

    private static bool Approximately(float left, float right)
    {
        return Math.Abs(left - right) < 0.0001f;
    }
}
