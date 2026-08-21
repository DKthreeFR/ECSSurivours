using System;
using System.Collections.Generic;

// 属性升级面板的显示状态和用户命令。
// ViewModel 不访问 ECS，Bridge 负责将 ECS 卡牌和金币状态转换到这里。
public sealed class UpgradeAttrPanelViewModel : UiViewModelBase
{
    private IReadOnlyList<UpgradeCardViewModel> options = Array.Empty<UpgradeCardViewModel>();

    public IReadOnlyList<UpgradeCardViewModel> Options => options;
    public int RefreshCost { get; private set; } = 1;
    public int Gold { get; private set; }
    public bool CanRefresh => IsVisible && RefreshCost > 0 && Gold >= RefreshCost;

    public event Action<int> SelectionRequested;
    public event Action RefreshRequested;

    // Bridge 在面板首次打开、选卡后刷新或金币变化时提交状态。
    public void SetState(
        IReadOnlyList<UpgradeCardViewModel> newOptions,
        int refreshCost,
        int gold,
        bool visible)
    {
        options = newOptions ?? Array.Empty<UpgradeCardViewModel>();
        RefreshCost = Math.Max(1, refreshCost);
        Gold = Math.Max(0, gold);

        if (visible)
        {
            Show();
        }
        else
        {
            Hide();
        }

        NotifyPropertyChanged(string.Empty);
    }

    public void RequestSelection(int index)
    {
        if (!IsVisible || index < 0 || index >= options.Count)
        {
            return;
        }

        SelectionRequested?.Invoke(index);
    }

    public void RequestRefresh()
    {
        if (CanRefresh)
        {
            RefreshRequested?.Invoke();
        }
    }

    public override void Dispose()
    {
        SelectionRequested = null;
        RefreshRequested = null;
        base.Dispose();
    }
}
