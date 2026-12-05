using Fantasy;
using Fantasy.Async;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>房间内部面板：展示状态并发送准备、开始、离开意图。</summary>
public sealed class RoomPanel : MonoBehaviour
{
    private FantasyNetworkManager network;
    [SerializeField]private Button readyButton, startButton, leaveButton;
    [SerializeField] private Button friendsButton;
    [SerializeField] private TextMeshProUGUI readyText, readyNumText, roomIdText;
    private bool localReady, localOwner, leaving;
    private bool starting;

    private void Awake()
    {
        network = FantasyNetworkManager.Instance;
        readyButton = FindChild("BtnReady")?.GetComponent<Button>();
        startButton = FindChild("BtnStartGame")?.GetComponent<Button>();
        leaveButton = FindChild("BtnLeaveRoom")?.GetComponent<Button>();
        friendsButton = FindChild("FriendsButton")?.GetComponent<Button>();
        readyText = FindChild("ReadyText")?.GetComponent<TextMeshProUGUI>();
        readyNumText = FindChild("ReadyNumText")?.GetComponent<TextMeshProUGUI>();
        roomIdText = FindChild("RoomIDText")?.GetComponent<TextMeshProUGUI>();
        readyButton?.onClick.AddListener(ToggleReady);
        startButton?.onClick.AddListener(OnStartClicked);
        leaveButton?.onClick.AddListener(OnLeaveClicked);
        friendsButton?.onClick.AddListener(OpenFriendsPanel);
    }

    private void OnEnable()
    {
        // 当状态广播先到、面板后完成异步实例化时，从网络层已经复制好的纯值快照
        // 恢复大厅显示。这样广播处理器不需要成为第二个面板创建入口。
        RefreshFromNetwork();
    }

    private void OnDestroy()
    {
        readyButton?.onClick.RemoveListener(ToggleReady);
        startButton?.onClick.RemoveListener(OnStartClicked);
        leaveButton?.onClick.RemoveListener(OnLeaveClicked);
        friendsButton?.onClick.RemoveListener(OpenFriendsPanel);
    }

    /// <summary>将服务端房间广播转换为“房主开始 / 成员准备”的面板状态。</summary>
    public void ApplyServerRoomState(G2C_RoomStateMessage message)
    {
        network ??= FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentRoom(message.RoomId, message.Players)) return;

        var readyCount = 0;
        foreach (var member in message.Players)
        {
            if (member.IsReady) readyCount++;
            if (member.RoomPlayerId != network.RoomPlayerId) continue;
            localReady = member.IsReady;
            localOwner = member.IsOwner;
        }

        ApplyRoomHeader(message.RoomId, message.Players.Count, readyCount);

        if (message.RoomState == 1) EnterCharacterSelect();
        if (message.RoomState == 2) EnterGame();
    }

    /// <summary>用网络管理器保存的最近成员快照恢复房间内 UI。</summary>
    private void RefreshFromNetwork()
    {
        network ??= FantasyNetworkManager.Instance;
        if (network == null || network.RoomId == 0 || network.RoomState != 0)
        {
            return;
        }

        var readyCount = 0;
        foreach (var member in network.RoomMembers)
        {
            if (member.IsReady) readyCount++;
            if (member.RoomPlayerId != network.RoomPlayerId) continue;
            localReady = member.IsReady;
            localOwner = member.IsOwner;
        }

        ApplyRoomHeader(network.RoomId, network.RoomMembers.Count, readyCount);
    }

    /// <summary>统一更新房间编号、准备人数和房主/成员按钮，避免广播与缓存恢复出现两套 UI 规则。</summary>
    private void ApplyRoomHeader(long roomId, int memberCount, int readyCount)
    {
        if (roomIdText != null) roomIdText.text = $"房间ID:{roomId}";
        if (readyNumText != null) readyNumText.text = $"{readyCount}/{memberCount}";
        if (readyText != null) readyText.text = localReady ? "取消准备" : "准备";
        if (readyButton != null) readyButton.gameObject.SetActive(!localOwner);
        if (startButton != null)
        {
            startButton.gameObject.SetActive(localOwner);
            // 开始是否合法由服务端判断，房主按钮保持可点击以便显示具体错误原因。
            startButton.interactable = localOwner && !starting;
        }
    }

    /// <summary>成员点击后发送准备状态反值，最终结果以后续服务端广播为准。</summary>
    private void ToggleReady()
    {
        if (localOwner) return;
        network?.SetRoomReady(!localReady);
    }

    /// <summary>服务端仍会重新检查房主身份和所有成员准备状态。</summary>
    private async FTask StartRoom()
    {
        if (starting || !localOwner || network == null) return;
        starting = true;
        ApplyRoomHeader(network.RoomId, network.RoomMembers.Count, CountReadyMembers());
        try
        {
            using var response = await network.StartRoom();
            if (response == null)
            {
                TipPanel.Show("开始游戏失败，当前没有可用的服务器连接。");
                return;
            }
            if (response.ErrorCode != 0)
            {
                TipPanel.Show(RoomUiErrorText.GetStartError(response.ErrorCode));
                return;
            }

            UIManager.Instance?.HidePanel(UiPanelId.Lobby);
        }
        finally
        {
            starting = false;
            if (gameObject.activeInHierarchy)
                ApplyRoomHeader(network.RoomId, network.RoomMembers.Count, CountReadyMembers());
        }
    }

    private int CountReadyMembers()
    {
        var count = 0;
        if (network == null) return count;
        foreach (var member in network.RoomMembers)
            if (member.IsReady) count++;
        return count;
    }

    private void OnStartClicked() => StartRoom().Coroutine();
    private void OnLeaveClicked() => LeaveRoom().Coroutine();

    /// <summary>打开房间中的好友面板，此时好友条目会显示邀请按钮。</summary>
    private void OpenFriendsPanel()
    {
        UIManager.Instance?.ShowPanel(UiPanelId.Friends);
    }

    /// <summary>成功离开后清除本地身份并回到大厅。</summary>
    private async FTask LeaveRoom()
    {
        if (leaving || network == null || network.RoomId == 0) return;
        leaving = true;
        if (leaveButton != null) leaveButton.interactable = false;
        try
        {
            using var response = await network.LeaveRoom();
            if (response == null)
            {
                TipPanel.Show("离开房间失败，当前没有可用的服务器连接。");
                return;
            }
            if (response.ErrorCode != 0)
            {
                TipPanel.Show(RoomUiErrorText.GetLeaveError(response.ErrorCode));
                return;
            }
            UIManager.Instance?.HidePanel(UiPanelId.Room);
            UIManager.Instance?.ShowPanel(UiPanelId.Lobby);
        }
        catch (System.Exception e)
        {
            TipPanel.Show("离开房间失败，请检查网络连接。");
            Debug.LogWarning(e.Message);
        }
        finally
        {
            leaving = false;
            if (leaveButton != null) leaveButton.interactable = true;
        }
    }

    private void EnterCharacterSelect()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Room);
        UIManager.Instance?.HidePanel(UiPanelId.Lobby);
        MyScenenManager.GetOrCreate().LoadCharacterSelectSceneAsync().Forget();
    }

    private void EnterGame()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Room);
        UIManager.Instance?.HidePanel(UiPanelId.Lobby);
        MyScenenManager.GetOrCreate().LoadGameSceneAsync().Forget();
    }

    private Transform FindChild(string name)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
        return null;
    }
}

/// <summary>房间业务错误码到 UI 文案的转换。只有少量大厅 UI 会共用，故与 RoomPanel 放在同一模块文件。</summary>
public static class RoomUiErrorText
{
    public static string GetJoinError(uint code) => code switch
    {
        10003 => "你已经在一个房间中，无法重复加入。",
        10004 => "该房间不存在，可能已经被关闭。",
        10005 => "该房间人数已满。",
        10009 => "该房间已经开始游戏，无法中途加入。",
        _ => $"加入房间失败，错误码：{code}。",
    };

    public static string GetCreateError(uint code) => code switch
    {
        10001 => "房间名称不能为空或过长。",
        10002 => "房间最大人数必须是 1～8 人。",
        10003 => "你已经在一个房间中，无法创建新房间。",
        _ => $"创建房间失败，错误码：{code}。",
    };

    public static string GetLeaveError(uint code) => code == 10020
        ? "当前不在有效房间中。" : $"离开房间失败，错误码：{code}。";

    public static string GetStartError(uint code) => code switch
    {
        10007 => "只有房主可以开始游戏。",
        10008 => "还有成员尚未准备。",
        _ => $"开始游戏失败，错误码：{code}。",
    };
}
