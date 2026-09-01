using System.Collections;
using Fantasy;
using Fantasy.Async;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>多人大厅：创建、输入 ID 加入、定时显示服务端等待房间。</summary>
public sealed class LobbyPanel : MonoBehaviour
{
    [SerializeField] private float refreshInterval = 3f;
    [SerializeField] private Button createButton, joinButton, closeButton;
    [SerializeField] private Button friendsButton;
    [SerializeField] private TMP_InputField roomIdInput;
    private Transform roomContent;
    private Coroutine refreshCoroutine;
    private bool refreshing;

    private void Start()
    {
        createButton = FindChild("BtnCreateRoom")?.GetComponent<Button>();
        joinButton = FindChild("BtnJoinRoom")?.GetComponent<Button>();
        closeButton = FindChild("CloseButton")?.GetComponent<Button>();
        friendsButton = FindChild("FriendsButton")?.GetComponent<Button>();
        roomIdInput = FindChild("RoomIdInputField")?.GetComponent<TMP_InputField>();
        roomContent = FindChild("Content");
        createButton?.onClick.AddListener(OpenCreatePanel);
        joinButton?.onClick.AddListener(OnJoinClicked);
        closeButton?.onClick.AddListener(Close);
        friendsButton?.onClick.AddListener(OpenFriendsPanel);
        StartRefresh();
    }

    private void OnEnable() => StartRefresh();
    private void OnDisable()
    {
        if (refreshCoroutine != null) StopCoroutine(refreshCoroutine);
        refreshCoroutine = null;
    }

    private void OnDestroy()
    {
        createButton?.onClick.RemoveListener(OpenCreatePanel);
        joinButton?.onClick.RemoveListener(OnJoinClicked);
        closeButton?.onClick.RemoveListener(Close);
        friendsButton?.onClick.RemoveListener(OpenFriendsPanel);
    }

    /// <summary>立即刷新一次并按 Inspector 间隔轮询。</summary>
    private void StartRefresh()
    {
        if (refreshCoroutine == null && gameObject.activeInHierarchy)
            refreshCoroutine = StartCoroutine(RefreshLoop());
    }

    private IEnumerator RefreshLoop()
    {
        while (true)
        {
            RefreshRooms().Coroutine();
            yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, refreshInterval));
        }
    }

    private void OpenCreatePanel() => UIManager.Instance?.ShowPanel(UiPanelId.CreateRoom);

    private void OnJoinClicked() => JoinByInput().Coroutine();

    private async FTask JoinByInput()
    {
        if (roomIdInput == null || !long.TryParse(roomIdInput.text.Trim(), out var id) || id <= 0)
        {
            TipPanel.Show("请输入正确的房间 ID。");
            return;
        }
        await JoinRoom(id);
    }

    /// <summary>由 LobbySingleRoom 点击调用。</summary>
    public void JoinFromList(long roomId) => JoinRoom(roomId).Coroutine();

    /// <summary>向服务端请求大厅房间列表。</summary>
    private async FTask RefreshRooms()
    {
        var network = FantasyNetworkManager.Instance;
        if (refreshing || network == null || !network.IsConnected) return;
        refreshing = true;
        try
        {
            using var response = await network.QueryRoomList();
            if (response != null && response.ErrorCode == 0) await RebuildRoomList(response);
        }
        catch (System.Exception e) { Debug.LogWarning($"[FantasyNetLobby] 刷新失败: {e.Message}"); }
        finally { refreshing = false; }
    }

    private async FTask RebuildRoomList(G2C_QueryRoomListResponse response)
    {
        if (roomContent == null || UIManager.Instance == null) return;
        for (var i = roomContent.childCount - 1; i >= 0; i--) Destroy(roomContent.GetChild(i).gameObject);
        var prefab = await UIManager.Instance.GetAssetAsync<GameObject>("LobbySingleRoom");
        if (prefab == null) return;
        foreach (var room in response.Rooms)
        {
            if (room == null || room.RoomId == 0) continue;
            var item = Instantiate(prefab, roomContent, false);
            (item.GetComponent<LobbySingleRoom>() ?? item.AddComponent<LobbySingleRoom>())
                .Configure(room.RoomId, room.RoomName, room.CurrentPlayerCount, room.MaxPlayerCount, this);
        }
    }

    /// <summary>用服务器响应确认身份后打开房间面板。</summary>
    private async FTask JoinRoom(long roomId)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsConnected) { TipPanel.Show("当前没有可用的服务器连接。"); return; }
        try
        {
            using var response = await network.JoinRoom(roomId);
            if (response == null) { TipPanel.Show("加入房间失败，请检查网络连接。"); return; }
            if (response.ErrorCode != 0) { TipPanel.Show(RoomUiErrorText.GetJoinError(response.ErrorCode)); return; }
            UIManager.Instance?.HidePanel(UiPanelId.Lobby);
            UIManager.Instance?.ShowPanel(UiPanelId.Room);
        }
        catch (System.Exception e) { TipPanel.Show("加入房间失败，请检查网络连接。"); Debug.LogWarning(e.Message); }
    }

    private void Close()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Lobby);
        UIManager.Instance?.ShowPanel(UiPanelId.MainMenu);
    }

    /// <summary>打开大厅中的好友面板。</summary>
    private void OpenFriendsPanel()
    {
        UIManager.Instance?.ShowPanel(UiPanelId.Friends);
    }

    private Transform FindChild(string name)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
        return null;
    }
}
