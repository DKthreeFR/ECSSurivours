using System;

// 波次 HUD 的显示数据。
// ViewModel 不查询 ECS，只接收 Bridge 转换后的波次状态。
public sealed class WaveStatusViewModel : UiViewModelBase
{
    public int CurrentWaveNumber { get; private set; }
    public int RemainingEnemies { get; private set; }
    public int RemainingSeconds { get; private set; }
    public bool HasWaveTimer { get; private set; }
    public bool IsWaveEnded { get; private set; }
    public bool IsFinished { get; private set; }

    // Bridge 每帧提交当前波次的显示状态。
    // 倒计时在 Bridge 中先转换为整数秒，View 只负责显示文本。
    public void SetState(
        int currentWaveNumber,
        int remainingEnemies,
        int remainingSeconds,
        bool hasWaveTimer,
        bool isWaveEnded,
        bool isFinished)
    {
        currentWaveNumber = Math.Max(0, currentWaveNumber);
        remainingEnemies = Math.Max(0, remainingEnemies);
        remainingSeconds = Math.Max(0, remainingSeconds);

        var changed = CurrentWaveNumber != currentWaveNumber ||
                      RemainingEnemies != remainingEnemies ||
                      RemainingSeconds != remainingSeconds ||
                      HasWaveTimer != hasWaveTimer ||
                      IsWaveEnded != isWaveEnded ||
                      IsFinished != isFinished;

        if (!changed)
        {
            return;
        }

        CurrentWaveNumber = currentWaveNumber;
        RemainingEnemies = remainingEnemies;
        RemainingSeconds = remainingSeconds;
        HasWaveTimer = hasWaveTimer;
        IsWaveEnded = isWaveEnded;
        IsFinished = isFinished;

        // 多个显示字段一起更新时统一刷新一次 View。
        NotifyPropertyChanged(string.Empty);
    }
}
