using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>大厅列表中的一个房间项。</summary>
public sealed class LobbySingleRoom : MonoBehaviour
{
    [SerializeField]private TextMeshProUGUI roomNameText;
   [SerializeField] private TextMeshProUGUI playerCountText;
    [SerializeField]private Button button;
    private long roomId;
    private LobbyPanel lobby;

    private void Awake()
    {
        roomNameText = FindChild("RoomNameText")?.GetComponent<TextMeshProUGUI>();
        playerCountText = FindChild("RoomPlayerNumText")?.GetComponent<TextMeshProUGUI>();
        button = GetComponent<Button>();
        button?.onClick.AddListener(Join);
    }

    private void OnDestroy() => button?.onClick.RemoveListener(Join);

    /// <summary>写入服务端返回的房间公开信息。</summary>
    public void Configure(long id, string name, int current, int max, LobbyPanel owner)
    {
        roomId = id;
        lobby = owner;
        if (roomNameText != null) roomNameText.text = name;
        if (playerCountText != null) playerCountText.text = $"{current}/{max}";
    }

    private void Join() => lobby?.JoinFromList(roomId);

    private Transform FindChild(string name)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }
}
