using UnityEngine;

public class UIManager : MonoBehaviour
{
  public static UIManager Instance;

  [Header("测试阶段 升级卡牌面板")]public UpgradeCardPanelView upgradeCardPanelView;
  private void Awake()
  {

    if(Instance != null)
    {
      Destroy(gameObject);
      return;
    }
    Instance = this;
  }
  public void ShowPanel(GameObject panel)
  {
    panel.SetActive(true);
  }
  public void HidePanel(GameObject panel)
  {
    panel.SetActive(false);
  }
  #region 测试开关对应面板

  public void ShowUpgradeCardPanel()
  {
    if (upgradeCardPanelView == null)
    {
      return;
    }

    ShowPanel(upgradeCardPanelView.gameObject);
    upgradeCardPanelView.RefreshCardsFromEcs();
  }
  public void HideUpgradeCardPanel()
  {
    if (upgradeCardPanelView == null)
    {
      return;
    }

    upgradeCardPanelView.ClearAndHide();
    HidePanel(upgradeCardPanelView.gameObject);
  }
  #endregion
}
