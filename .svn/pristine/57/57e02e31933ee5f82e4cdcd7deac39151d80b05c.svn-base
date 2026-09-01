using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// MainScene 的开始按钮。
// 按钮只表达“进入游戏”的 UI 意图，具体场景包和加载方式由 MyScenenManager 负责。
public sealed class MainPanel : MonoBehaviour
{
    [SerializeField] private Button startButton;
    [SerializeField] private Button DuoRenButton;

    private bool isLoading;

    private void Awake()
    {
        var singlePlayerButton = transform.Find("BtnStart");
        startButton ??= singlePlayerButton != null ? singlePlayerButton.GetComponent<Button>() : null;
        var multiplayerButton = transform.Find("BtDuoRenStart");
        DuoRenButton ??= multiplayerButton != null ? multiplayerButton.GetComponent<Button>() : null;
        startButton?.onClick.AddListener(OnStartClicked);
        DuoRenButton?.onClick.AddListener(OnDuoRenClicked);
    }

    private void OnDestroy()
    {
        startButton?.onClick.RemoveListener(OnStartClicked);
        DuoRenButton?.onClick.RemoveListener(OnDuoRenClicked);
    }

    private void OnStartClicked()
    {
        if (!isLoading)
        {
            StartGameAsync().Forget();
        }
    }

    /// <summary>
    /// 打开多人房间面板；面板加载、缓存和父节点都由 UIManager 统一处理。
    /// </summary>
    private void OnDuoRenClicked()
    {
        if (UIManager.Instance == null)
        {
            Debug.LogError("找不到 UIManager，无法打开多人房间面板。");
            return;
        }

        UIManager.Instance.HidePanel(UiPanelId.MainMenu);
        // 网络管理器跨场景保留账号；已登录时直接进入大厅。
        var network = FantasyNetworkManager.Instance;
        UIManager.Instance.ShowPanel(network != null && network.IsConnected && network.IsLoggedIn
            ? UiPanelId.Lobby
            : UiPanelId.Login);
    }

    /// <summary>
    /// 执行主界面开始按钮的 UI 流程。
    /// 场景地址、资源初始化等待和实际加载都由 MyScenenManager 处理，本脚本只负责按钮状态。
    /// </summary>
    private async UniTaskVoid StartGameAsync()
    {
        isLoading = true;
        if (startButton != null) startButton.interactable = false;

        try
        {
            UIManager.Instance?.HidePanel(UiPanelId.MainMenu);
            await MyScenenManager.GetOrCreate().LoadCharacterSelectSceneAsync();
        }
        finally
        {
            isLoading = false;
            if (startButton != null && gameObject.scene.IsValid())
            {
                startButton.interactable = true;
            }
        }
    }
}
