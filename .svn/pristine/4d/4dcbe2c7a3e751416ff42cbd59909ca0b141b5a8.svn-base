using TMPro;
using UnityEngine;

/// <summary>
/// 角色视觉预制体上的世界空间名字牌。
/// 组件由 PlayerVisualPresenter 自动补齐，因此旧角色预制体也能兼容。
/// </summary>
public sealed class PlayerNameplateView : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    private bool lastVisible = true;
    private string lastName = string.Empty;

    private void Awake()
    {
        FindText();
        Apply(string.Empty, false);
    }

    /// <summary>设置名字和可见状态；只有发生变化时才改 UI。</summary>
    public void SetUsername(string username, bool visible)
    {
        FindText();
        Apply(username, visible && !string.IsNullOrWhiteSpace(username));
    }

    private void FindText()
    {
        if (nameText != null)
        {
            return;
        }

        nameText = transform.Find("NameAnchor/NameWorlCanvas/Text (TMP)")?.GetComponent<TMP_Text>();
        nameText ??= GetComponentInChildren<TMP_Text>(true);
    }

    private void Apply(string username, bool visible)
    {
        username ??= string.Empty;
        if (nameText != null && lastName != username)
        {
            nameText.text = username;
            lastName = username;
        }

        // 同时检查实际 GameObject 状态，避免预制体初始状态或死亡复活流程留下错误缓存。
        if (lastVisible != visible || (nameText != null && nameText.gameObject.activeSelf != visible))
        {
            lastVisible = visible;
            if (nameText != null)
            {
                nameText.gameObject.SetActive(visible);
            }
        }
    }
}
