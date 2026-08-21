using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 属性升级面板的场景 View。
// 只负责动态创建四张属性牌、显示刷新费用和转发用户点击。
public sealed class UpgradeAttrPanelView : UiViewBase<UpgradeAttrPanelViewModel>
{
    [SerializeField] private GameObject upgradeAttrPanel;
    [SerializeField] private Transform cardContainer;
    private GameObject cardPrefab;
    [SerializeField] private Button refreshButton;
    [SerializeField] private TMP_Text refreshText;

    private string refreshTextTemplate = "刷新-{cost}";

    // 预制体由 UIManager 从 YooAsset 加载后注入，View 不保存资源路径或资源系统引用。
    public void Configure(GameObject prefab)
    {
        cardPrefab = prefab;
    }

    private void Awake()
    {
        EnsureReferences();

        // Bridge 和 View 位于同一个面板上，Unity 不保证两个脚本的 Awake 顺序。
        // 如果 Bridge 先绑定 ViewModel，refreshText 可能已经被渲染成“刷新-1”。
        // 只有仍然包含占位符的文本才是有效模板，避免把旧费用当成固定文本保存。
        if (refreshText != null &&
            !string.IsNullOrEmpty(refreshText.text) &&
            refreshText.text.Contains("{cost}"))
        {
            refreshTextTemplate = refreshText.text;
        }

        if (ViewModel != null)
        {
            RefreshView();
        }
    }

    protected override void OnBind(UpgradeAttrPanelViewModel viewModel)
    {
        // Bridge 的 Awake 与 View 的 Awake 顺序不固定，绑定时再次确保按钮引用有效。
        EnsureReferences();
        refreshButton?.onClick.AddListener(viewModel.RequestRefresh);
    }

    protected override void OnUnbind(UpgradeAttrPanelViewModel viewModel)
    {
        refreshButton?.onClick.RemoveListener(viewModel.RequestRefresh);
    }

    protected override void RefreshView()
    {
        if (ViewModel == null)
        {
            return;
        }

        upgradeAttrPanel?.SetActive(ViewModel.IsVisible);
        if (refreshText != null)
        {
            refreshText.text = refreshTextTemplate.Replace("{cost}", ViewModel.RefreshCost.ToString());
        }

        if (refreshButton != null)
        {
            refreshButton.interactable = ViewModel.CanRefresh;
        }

        if (!ViewModel.IsVisible || cardContainer == null || cardPrefab == null)
        {
            return;
        }

        ClearCards();
        for (var index = 0; index < ViewModel.Options.Count; index++)
        {
            var option = ViewModel.Options[index];
            var cardTransform = UnityEngine.Object.Instantiate(
                cardPrefab.transform,
                cardContainer,
                false);
            var card = cardTransform.GetComponent<UpgradeAttrCardView>() ??
                       cardTransform.gameObject.AddComponent<UpgradeAttrCardView>();
            card.Initialize(index, option.Icon, option.DisplayName, option.Description, ViewModel.RequestSelection);
        }
    }

    private void ClearCards()
    {
        if (cardContainer == null)
        {
            return;
        }

        for (var index = cardContainer.childCount - 1; index >= 0; index--)
        {
            Destroy(cardContainer.GetChild(index).gameObject);
        }
    }

    private void EnsureReferences()
    {
        upgradeAttrPanel ??= gameObject;
        cardContainer ??= FindChild<Transform>("CardContainer");
        refreshButton ??= FindChild<Button>("ButtonRefresh");
        refreshText ??= FindChild<TMP_Text>("Text (TMP)");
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

        return null;
    }
}
