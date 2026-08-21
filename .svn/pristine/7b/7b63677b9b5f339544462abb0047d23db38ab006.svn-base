using TMPro;
using UnityEngine;

// NotifyView 的场景 View。
// 根节点保持激活，只有 NotifyText 子对象根据 ViewModel 的可见状态切换。
// 这样通知隐藏后 Bridge 仍能继续监听后续波次。
public sealed class NotifyView : UiViewBase<NotifyViewModel>
{
    [SerializeField] private TMP_Text notifyText;

    private void Awake()
    {
        // 当前 UI 是在场景中手工搭建的，按既有对象名自动绑定文本控件。
        notifyText ??= FindChild<TMP_Text>("NotifyText");

        if (ViewModel != null)
        {
            RefreshView();
        }
    }

    protected override void RefreshView()
    {
        if (notifyText == null || ViewModel == null)
        {
            return;
        }

        notifyText.text = ViewModel.Message;
        notifyText.gameObject.SetActive(ViewModel.IsVisible);
    }

    private TComponent FindChild<TComponent>(string objectName)
        where TComponent : Component
    {
        foreach (var component in GetComponentsInChildren<TComponent>(true))
        {
            if (component.name == objectName)
            {
                return component;
            }
        }

        Debug.LogWarning($"NotifyView 找不到子对象 {objectName}。", this);
        return null;
    }
}
