using Fantasy.Async;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>创建房间弹窗：收集名称和最大人数并发送创建意图。</summary>
public sealed class CreateRoomPanel : MonoBehaviour
{
    // 客户端只负责输入体验；服务端会再次校验人数范围。
    private const int MinPlayerCount = 1;
    private const int MaxPlayerCount = 8;
    [SerializeField] private TMP_InputField roomNameInput;
    [SerializeField] private TMP_InputField maxPlayerInput;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button closeButton;
    private bool creating;

    private void Awake()
    {
        roomNameInput = FindChild("RoomNameInputField")?.GetComponent<TMP_InputField>();
        maxPlayerInput = FindChild("RoomMaxPlayerInputField")?.GetComponent<TMP_InputField>();
        confirmButton = FindChild("ConfirmButton")?.GetComponent<Button>();
        closeButton = FindChild("CloseButton")?.GetComponent<Button>();
        if (maxPlayerInput != null)
        {
            maxPlayerInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            maxPlayerInput.characterLimit = 1;
            if (string.IsNullOrWhiteSpace(maxPlayerInput.text)) maxPlayerInput.text = "2";
        }
        confirmButton?.onClick.AddListener(OnConfirmClicked);
        closeButton?.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        confirmButton?.onClick.RemoveListener(OnConfirmClicked);
        closeButton?.onClick.RemoveListener(Close);
    }

    private void OnConfirmClicked() => CreateRoom().Coroutine();

    /// <summary>调用创建 RPC；实际房间和房主身份由服务端创建。</summary>
    private async FTask CreateRoom()
    {
        if (creating) return;
        var roomName = roomNameInput != null ? roomNameInput.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(roomName))
        {
            TipPanel.Show("请输入房间名称。");
            return;
        }

        if (maxPlayerInput == null ||
            !int.TryParse(maxPlayerInput.text.Trim(), out var maxPlayerCount) ||
            maxPlayerCount < MinPlayerCount || maxPlayerCount > MaxPlayerCount)
        {
            TipPanel.Show($"房间最大人数必须是 {MinPlayerCount}～{MaxPlayerCount} 人。");
            return;
        }

        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsConnected)
        {
            TipPanel.Show("当前没有可用的服务器连接。");
            return;
        }

        creating = true;
        if (confirmButton != null) confirmButton.interactable = false;
        try
        {
            using var response = await network.CreateRoom(roomName, maxPlayerCount);
            if (response == null)
            {
                TipPanel.Show("创建房间失败，请检查网络连接。");
                return;
            }
            if (response.ErrorCode != 0)
            {
                TipPanel.Show(RoomUiErrorText.GetCreateError(response.ErrorCode));
                return;
            }

            UIManager.Instance?.HidePanel(UiPanelId.CreateRoom);
            UIManager.Instance?.HidePanel(UiPanelId.Lobby);
            UIManager.Instance?.ShowPanel(UiPanelId.Room);
        }
        catch (System.Exception exception)
        {
            TipPanel.Show("创建房间失败，请检查网络连接。");
            Debug.LogWarning($"[FantasyNetLobby] 创建房间异常: {exception.Message}");
        }
        finally
        {
            creating = false;
            if (confirmButton != null) confirmButton.interactable = true;
        }
    }

    private void Close() => UIManager.Instance?.HidePanel(UiPanelId.CreateRoom);

    private Transform FindChild(string name)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }
}
