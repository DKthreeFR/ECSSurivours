using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>统一显示大厅和房间操作的可预期失败原因。</summary>
public sealed class TipPanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI tipText;
    [SerializeField] private Button closeButton;

    private void Awake()
    {
        tipText = FindChild("TipText")?.GetComponent<TextMeshProUGUI>();
        closeButton = FindChild("CloseButton")?.GetComponent<Button>();
        closeButton?.onClick.AddListener(Close);
    }

    private void OnDestroy() => closeButton?.onClick.RemoveListener(Close);

    /// <summary>取得 UIManager 中的面板后写入本次提示文本。</summary>
    public static void Show(string text) => ShowAsync(text).Forget();

    private static async UniTaskVoid ShowAsync(string text)
    {
        if (UIManager.Instance == null)
        {
            Debug.LogWarning($"[FantasyNetRoom] {text}");
            return;
        }

        var panel = await UIManager.Instance.GetPanelAsync(UiPanelId.Tip);
        if (panel == null) return;
        var tip = panel.GetComponent<TipPanel>() ?? panel.AddComponent<TipPanel>();
        tip.SetText(text);
    }

    /// <summary>更新当前提示，不保存任何服务端数据。</summary>
    public void SetText(string text)
    {
        tipText ??= FindChild("TipText")?.GetComponent<TextMeshProUGUI>();
        if (tipText != null) tipText.text = text;
    }

    private void Close() => UIManager.Instance?.HidePanel(UiPanelId.Tip);

    private Transform FindChild(string name)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
        return null;
    }
}
