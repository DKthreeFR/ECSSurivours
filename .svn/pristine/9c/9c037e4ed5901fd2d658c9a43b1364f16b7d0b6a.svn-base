using TMPro;
using UnityEngine;
using UnityEngine.UI;

// PlayerStatus 的场景 View。
// 只负责把 ViewModel 数据显示到血条、经验条、等级文本和金币文本。
// AvatarIcon 暂时不参与绑定，后续多角色系统接入时再增加头像数据。
public sealed class PlayerStatusView : UiViewBase<PlayerStatusViewModel>
{
    [SerializeField] private Image healthBarValueImage;
    [SerializeField] private Image experienceBarValueImage;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text moneyText;

    private void Awake()
    {
        // 当前场景是手工搭建的，先按稳定对象名自动绑定；以后制作预制体时可改为 Inspector 引用。
        healthBarValueImage ??= FindChild<Image>("HealthBarValueImage");
        experienceBarValueImage ??= FindChild<Image>("ExperienceBarValueImage");
        levelText ??= FindChild<TMP_Text>("LevelText");
        moneyText ??= FindChild<TMP_Text>("MoneyText");

        // 如果 Bridge 比 View 更早执行 Awake，绑定时可能还没有完成子控件查找。
        // 这里补一次刷新，确保两种 Awake 顺序都能正确显示初始值。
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

        if (healthBarValueImage != null)
        {
            healthBarValueImage.fillAmount = ViewModel.HealthRatio;
        }

        if (experienceBarValueImage != null)
        {
            experienceBarValueImage.fillAmount = ViewModel.ExperienceRatio;
        }

        if (levelText != null)
        {
            levelText.text = $"Lv.{ViewModel.Level}";
        }

        if (moneyText != null)
        {
            moneyText.text = $"金币：{ViewModel.Gold}";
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

        Debug.LogWarning($"PlayerStatusView 找不到子对象 {objectName}。", this);
        return null;
    }
}
