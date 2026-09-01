#if FANTASY_UNITY
using System;
using Cysharp.Threading.Tasks;
using Fantasy;
using Fantasy.Async;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友面板：列表、申请、添加和房间内邀请均由此统一绑定。</summary>
public sealed class FriendsPanel : MonoBehaviour
{
    // 两个 ScrollView 本体：按钮切换时直接控制它们的显示状态。
    [SerializeField] private GameObject friendScrollView;
    [SerializeField] private GameObject requestScrollView;
    // 两个 ScrollView 的 Content：动态条目分别挂载到这里。
    [SerializeField] private Transform friendContent;
    [SerializeField] private Transform requestContent;
    [SerializeField] private GameObject addPanel;
    [SerializeField] private TMP_InputField addInput;
    [SerializeField] private Button listButton;
    [SerializeField] private Button requestButton;
    [SerializeField] private Button addButton;
    [SerializeField] private Button addCancel;
    [SerializeField] private Button addConfirm;
    [SerializeField] private Button deleteModeButton;
    [SerializeField] private Button closeButton;
    private bool showRequests;
    private bool deleteMode;
    private int rebuildVersion;

    private void Awake()
    {
        // 预制体通过节点名称查找控件，避免把场景对象引用写死在脚本中。
        LogMissing("FriendsListButton", listButton);
        LogMissing("FriendRequestButton", requestButton);
        LogMissing("FriendScrollView", friendScrollView);
        LogMissing("RequestScrollView", requestScrollView);
        LogMissing("CloseButton", closeButton);
        // 按钮只切换当前视图，真正的数据由网络快照提供。
        listButton?.onClick.AddListener(ShowFriendList);
        requestButton?.onClick.AddListener(ShowRequestList);
        addButton?.onClick.AddListener(ShowAddPanel);
        addCancel?.onClick.AddListener(HideAddPanel);
        addConfirm?.onClick.AddListener(AddFriendClicked);
        deleteModeButton?.onClick.AddListener(ToggleDeleteMode);
        closeButton?.onClick.AddListener(CloseFriendsPanel);
        var network = FantasyNetworkManager.Instance;
        if (network != null) network.FriendsChanged += OnFriendsChanged;
    }

    private void CloseFriendsPanel()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Friends);
    }

    private void OnEnable()
    {
        // 每次打开面板都回到好友列表，并主动向服务端请求最新快照。
        showRequests = false;
        ApplyViewVisibility();
        // 面板可能在网络管理器之后才创建，确保不会遗漏好友快照事件。
        var network = FantasyNetworkManager.Instance;
        if (network != null)
        {
            network.FriendsChanged -= OnFriendsChanged;
            network.FriendsChanged += OnFriendsChanged;
        }
        Rebuild().Forget();
        RefreshFromServer().Forget();
    }

    private void OnDestroy()
    {
        // 面板销毁时解除事件，防止网络管理器继续回调已销毁对象。
        var network = FantasyNetworkManager.Instance;
        if (network != null) network.FriendsChanged -= OnFriendsChanged;
    }

    // 显示好友列表。
    private void ShowFriendList()
    {
        showRequests = false;
        ApplyViewVisibility();
        Rebuild().Forget();
    }
    // 显示好友申请列表。
    private void ShowRequestList()
    {
        showRequests = true;
        ApplyViewVisibility();
        Rebuild().Forget();
        // 每次打开申请列表都向服务端查询，避免错过面板未打开时产生的主动推送。
        RefreshFromServer().Forget();
    }
    // 打开或关闭添加好友的小面板。
    private void ShowAddPanel() { if (addPanel != null) addPanel.SetActive(true); }
    private void HideAddPanel() { if (addPanel != null) addPanel.SetActive(false); }
    private void ToggleDeleteMode() { deleteMode = !deleteMode; Rebuild().Forget(); }
    // 服务端快照变化时，刷新当前可见列表。
    private void OnFriendsChanged() { if (isActiveAndEnabled) Rebuild().Forget(); }

    /// <summary>读取查询 RPC 的返回值，避免只依赖服务端主动推送。</summary>
    private async UniTaskVoid RefreshFromServer()
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null) return;

        using var response = await network.QueryFriends();
        if (response == null)
        {
            Debug.LogWarning("[FriendsPanel] 好友查询没有收到服务端响应。", this);
            return;
        }

        if (response.ErrorCode == 0)
        {
            Debug.Log($"[FriendsPanel] 好友查询成功: Friends={response.Friends.Count}, Requests={response.Requests.Count}", this);
            network.SetFriends(response);
        }
        else
        {
            Debug.LogWarning($"[FriendsPanel] 好友查询失败: ErrorCode={response.ErrorCode}", this);
        }
    }

    private async UniTaskVoid Rebuild()
    {
        // 将网络管理器保存的纯数据快照转换成 UI 条目。
        var network = FantasyNetworkManager.Instance;
        if (network == null) return;
        var version = ++rebuildVersion;
        var showingRequests = showRequests;
        SetText("PlayerUserName", network.UserName);
        SetText("PlayerAccoutId", network.AccountId.ToString());
        SetText("PlayerAccoutIdTitle", network.AccountId.ToString());
        // 切换整个 ScrollView，避免只隐藏 Content 后仍然留下遮罩或滚动区域。
        ApplyViewVisibility();
        var content = showingRequests ? requestContent : friendContent;
        if (content == null)
        {
            Debug.LogError($"[FriendsPanel] {(showingRequests ? "Request" : "Friend")}ScrollView 的 Content 未找到。", this);
            return;
        }

        if (UIManager.Instance == null) return;
        // 先清理旧条目，避免重复刷新时出现重复好友。
        for (var i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        var prefab = await UIManager.Instance.GetAssetAsync<GameObject>(showingRequests ? "FriendsSingleRequest" : "FriendSinglePrefab");
        // 异步加载期间用户可能已经切换了标签，丢弃过期的重建结果。
        if (version != rebuildVersion || showingRequests != showRequests || !isActiveAndEnabled) return;
        if (prefab == null)
        {
            Debug.LogError($"[FriendsPanel] 无法加载好友条目预制体: {(showingRequests ? "FriendsSingleRequest" : "FriendSinglePrefab")}。请重新构建 UIPrefab 包。", this);
            return;
        }

        Debug.Log($"[FriendsPanel] 重建{(showingRequests ? "申请" : "好友")}列表: Count={(showingRequests ? network.FriendRequests.Count : network.Friends.Count)}, Prefab={prefab.name}", this);
        // 申请条目只有接受/拒绝按钮；好友条目根据场景显示聊天或邀请按钮。
        if (showingRequests)
        {
            foreach (var item in network.FriendRequests)
            {
                var instance = Instantiate(prefab, content, false);
                (instance.GetComponent<FriendsSingleRequest>() ?? instance.AddComponent<FriendsSingleRequest>()).Configure(item);
            }
        }
        else
        {
            foreach (var item in network.Friends)
            {
                var instance = Instantiate(prefab, content, false);
                (instance.GetComponent<FriendSingleView>() ?? instance.AddComponent<FriendSingleView>()).Configure(item, deleteMode);
            }
        }
    }

    /// <summary>让两个标签按钮直接控制两个 ScrollView 的 GameObject。</summary>
    private void ApplyViewVisibility()
    {
        if (friendScrollView != null) friendScrollView.SetActive(!showRequests);
        if (requestScrollView != null) requestScrollView.SetActive(showRequests);
    }

    public async void AddFriendClicked()
    {
        // 这里只发送账号 ID；好友关系和目标是否存在由服务端验证。
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsLoggedIn || !network.IsConnected)
        {
            TipPanel.Show("当前未登录或网络连接已断开。");
            return;
        }

        if (addInput == null || !long.TryParse(addInput.text.Trim(), out var accountId) || accountId <= 0)
        {
            TipPanel.Show("请输入有效的账号 ID。");
            return;
        }

        using var response = await network.AddFriend(accountId);
        if (response == null)
        {
            TipPanel.Show("添加好友失败：网络连接不可用。");
            return;
        }

        if (response.ErrorCode != 0)
        {
            TipPanel.Show($"添加好友失败：{response.ErrorCode}");
            return;
        }

        HideAddPanel();
        // 添加成功后主动查询一次，兼容目标离线时没有即时推送的情况。
        RefreshFromServer().Forget();
    }

    private void SetText(string objectName, string value)
    {
        var text = Find(objectName)?.GetComponent<TMP_Text>();
        if (text != null) text.text = value;
    }

    private Transform Find(string path) => transform.Find(path) ?? FindByName(path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path);
    private Transform FindByName(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true)) if (child.name == objectName) return child;
        return null;
    }

    private void LogMissing(string objectName, UnityEngine.Object value)
    {
        if (value == null)
        {
            Debug.LogWarning($"[FriendsPanel] 未找到控件: {objectName}", this);
        }
    }
}
#endif
