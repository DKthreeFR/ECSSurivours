using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 游戏内设置面板。设置项由预制体自身负责；本脚本只处理关闭和离开房间。
/// </summary>
public sealed class SettingPanel : MonoBehaviour
{
    [SerializeField] private Button backToMainButton;
    [SerializeField] private Button closeButton;
    private bool isReturning;

    private void Awake()
    {
        backToMainButton ??= FindButton("BackToMainButton");
        // 当前预制体节点拼写为 CloseButtin，同时兼容以后修正后的名称。
        closeButton ??= FindButton("CloseButton") ?? FindButton("CloseButtin");
        backToMainButton?.onClick.AddListener(OnBackToMainClicked);
        closeButton?.onClick.AddListener(OnCloseClicked);
    }

    private void OnEnable()
    {
        var isGameScene = SceneManager.GetActiveScene().name == "GameScene";
        if (backToMainButton != null)
        {
            backToMainButton.gameObject.SetActive(isGameScene);
            // 面板实例会被 UIManager 缓存复用；上一次返回流程可能将按钮置灰，
            // 每次重新打开时都要恢复为可点击状态。
            backToMainButton.interactable = isGameScene;
        }
        isReturning = false;
    }

    private void OnDestroy()
    {
        backToMainButton?.onClick.RemoveListener(OnBackToMainClicked);
        closeButton?.onClick.RemoveListener(OnCloseClicked);
    }

    private void OnCloseClicked()
    {
        if (!isReturning) UIManager.Instance?.HidePanel(UiPanelId.Setting);
    }

    private void OnBackToMainClicked()
    {
        if (!isReturning) ReturnToMainAsync().Forget();
    }

    /// <summary>
    /// 清理当前客户端运行时玩家，通知服务端离房，然后返回 MainScene。
    /// 即使请求失败（例如连接已断开），也继续清理本地状态并返回主界面。
    /// </summary>
    private async UniTaskVoid ReturnToMainAsync()
    {
        isReturning = true;
        if (backToMainButton != null) backToMainButton.interactable = false;

        // 先禁止玩家初始化系统继续为旧实体排队结构变化命令。
        PlayerSpawnSystem.BeginRuntimeCleanup();

        var network = FantasyNetworkManager.Instance;
        if (network != null && network.RoomId != 0)
        {
            try
            {
                using var response = await network.LeaveRoom();
                if (response == null || response.ErrorCode != 0)
                {
                    Debug.LogWarning("离开房间未成功，仍继续清理本地状态并返回主界面。");
                    network.ClearRoomIdentity();
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"离开房间请求异常，继续返回主界面: {exception.Message}");
                network.ClearRoomIdentity();
            }
        }

        // 离房响应会清空网络身份，先让本帧已经排队的 ECS ECB 完成播放，
        // 再销毁动态玩家，避免 ECB 后续继续操作已经不存在的实体。
        await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate);
        PlayerSpawnSystem.DestroyRuntimePlayers();

        UIManager.Instance?.HidePanel(UiPanelId.Setting);
        await MyScenenManager.GetOrCreate().LoadMainSceneAsync();
    }

    private Button FindButton(string nodeName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == nodeName) return child.GetComponent<Button>();
        }
        return null;
    }
}
