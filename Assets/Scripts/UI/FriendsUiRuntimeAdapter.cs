using Cysharp.Threading.Tasks;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 将主工程 UIManager 的面板/资源操作暴露为热更新好友 UI 可使用的稳定接口。
/// </summary>
public sealed class FriendsUiRuntimeAdapter : IFriendsUiRuntime
{
    private readonly UIManager manager;

    public FriendsUiRuntimeAdapter(UIManager manager)
    {
        this.manager = manager;
    }

    public void Dispose()
    {
        FriendsRuntime.ClearUi(this);
    }

    public async Task<GameObject> GetPanelAsync(FriendsUiPanel panel)
    {
        return manager == null ? null : await manager.GetPanelAsync(ToPanelId(panel));
    }

    public async Task<GameObject> GetAssetAsync(string address)
    {
        return manager == null ? null : await manager.GetAssetAsync<GameObject>(address);
    }

    public void HidePanel(FriendsUiPanel panel)
    {
        manager?.HidePanel(ToPanelId(panel));
    }

    public void ShowTip(string text)
    {
        TipPanel.Show(text);
    }

    private static UiPanelId ToPanelId(FriendsUiPanel panel)
    {
        return panel switch
        {
            FriendsUiPanel.Friends => UiPanelId.Friends,
            FriendsUiPanel.Chat => UiPanelId.Chat,
            FriendsUiPanel.Tip => UiPanelId.Tip,
            _ => UiPanelId.Friends
        };
    }
}
