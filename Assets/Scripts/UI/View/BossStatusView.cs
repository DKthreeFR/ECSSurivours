using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BossStatus 的场景 View。
// 只负责把 ViewModel 数据显示到 Boss 名称和血条，不直接查询 ECS。
public sealed class BossStatusView : UiViewBase<BossStatusViewModel>
{
    [SerializeField] private TMP_Text bossNameText;
    [SerializeField] private Image bossHealthBarValueImage;
    [SerializeField] private GameObject bossHealthBarRoot;

    private void Awake()
    {
        // 当前 UI 是手工搭建的，先按场景中的稳定对象名自动绑定。
        bossNameText ??= FindChild<TMP_Text>("BossNameText");
        bossHealthBarValueImage ??= FindChild<Image>("BossHealthBarValue");
        bossHealthBarRoot ??= FindChildObject("BossHealthBar");

        if (ViewModel != null)
        {
            RefreshView();
        }
    }

    protected override void RefreshView()
    {
        if (ViewModel == null)
        {
            return;
        }

        if (bossNameText != null)
        {
            bossNameText.text = ViewModel.BossName;
            // 根节点保持激活，避免隐藏后 Bridge 无法继续检测后续 Boss。
            bossNameText.gameObject.SetActive(ViewModel.IsVisible);
        }

        if (bossHealthBarValueImage != null)
        {
            bossHealthBarValueImage.fillAmount = ViewModel.HealthRatio;
        }

        if (bossHealthBarRoot != null)
        {
            bossHealthBarRoot.SetActive(ViewModel.IsVisible);
        }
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

        Debug.LogWarning($"BossStatusView 找不到子对象 {objectName}。", this);
        return null;
    }

    private GameObject FindChildObject(string objectName)
    {
        foreach (var transform in GetComponentsInChildren<Transform>(true))
        {
            if (transform.name == objectName)
            {
                return transform.gameObject;
            }
        }

        Debug.LogWarning($"BossStatusView 找不到子对象 {objectName}。", this);
        return null;
    }
}
