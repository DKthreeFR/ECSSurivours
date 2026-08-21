using TMPro;
using UnityEngine;

// WaveStatus 的场景 View。
// 只负责把 ViewModel 数据显示到波次编号、倒计时和剩余敌人文本。
public sealed class WaveStatusView : UiViewBase<WaveStatusViewModel>
{
    [SerializeField] private TMP_Text waveNumberText;
    [SerializeField] private TMP_Text waveTimer;
    [SerializeField] private TMP_Text remainEnemyText;

    private void Awake()
    {
        // 当前 UI 是在场景中手工搭建的，先按既有对象名自动绑定。
        waveNumberText ??= FindChild<TMP_Text>("WaveNumberText");
        waveTimer ??= FindChild<TMP_Text>("WaveTimer");
        remainEnemyText ??= FindChild<TMP_Text>("RemainEnemyText");

        // Bridge 和 View 的 Awake 顺序不固定，绑定完成后由 Bind 再执行一次刷新。
        if (ViewModel != null)
        {
            RefreshView();
        }
    }

    protected override void RefreshView()
    {
        if (ViewModel == null)
        {
            return;
        }

        if (waveNumberText != null)
        {
            waveNumberText.text = ViewModel.CurrentWaveNumber > 0
                ? $"当前波次：第{ViewModel.CurrentWaveNumber}波"
                : "当前波次：--";
        }

        if (waveTimer != null)
        {
            if (ViewModel.IsFinished || ViewModel.IsWaveEnded)
            {
                waveTimer.text = "波次结束";
            }
            else if (ViewModel.HasWaveTimer)
            {
                waveTimer.text = $"波次剩余时间\n{ViewModel.RemainingSeconds}秒";
            }
            else
            {
                waveTimer.text = "波次进行中";
            }
        }

        if (remainEnemyText != null)
        {
            remainEnemyText.text = $"剩余敌人：{ViewModel.RemainingEnemies}";
        }
    }

    private TComponent FindChild<TComponent>(string objectName)
        where TComponent : Component
    {
        foreach (var component in GetComponentsInChildren<TComponent>(true))
        {
            if (component.name == objectName)
            {
                return component;
            }
        }

        Debug.LogWarning($"WaveStatusView 找不到子对象 {objectName}。", this);
        return null;
    }
}
