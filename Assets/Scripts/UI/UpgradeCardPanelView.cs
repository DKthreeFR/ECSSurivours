using Unity.Entities;
using UnityEngine;

// 升级卡牌面板的动态创建和选择提交
public class UpgradeCardPanelView : MonoBehaviour
{

    //关联CardContainer和卡片预制体创建在其下
    [SerializeField] private GameObject upgradeCardPanel;
    [SerializeField] private Transform cardContainer;
    [SerializeField] private UpgradeCardView cardPrefab;

    //Unity  ECS世界
    private World world;
    //读取和修改ECS实体数据
    private EntityManager entityManager;
    //查询玩家实体
    private EntityQuery playerQuery;

    //当前UI显示几张牌以及当前是否已经显示卡牌
    private int displayedOptionCount = -1;
    private bool displayedWaitingState;

    private void Awake()
    {
      if(upgradeCardPanel == null)
    {
      upgradeCardPanel = gameObject;
    }
  

      //获取当前ECS世界
        world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
        {
            enabled = false;
            return;
        }
      //初始化ECS相关内容 保存实体管理器和 查询玩家字段 
        entityManager = world.EntityManager;
        playerQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>());

        //面板显示状态由UIManager统一控制
    }

    // 由UIManager在玩家进入升级选择状态时调用
    public void RefreshCardsFromEcs()
    {
      //如果实体世界不存在直接范围 防御性检测
        if (world == null || !world.IsCreated || playerQuery.IsEmptyIgnoreFilter)
        {
            return;
        }

        //获取玩家实体
        var playerEntity = playerQuery.GetSingletonEntity();
        if (!entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity))
        {
            return;
        }
      
      //获取玩家升级选择状态 写入是否处于选牌界面 以及选择哪张牌
        var choiceState = entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity);
        if (!choiceState.IsWaitingForSelection)
        {
            return;
        }
      
      //获取玩家升级卡牌Buffer
        var options = entityManager.GetBuffer<UpgradeCardOption>(playerEntity);
        //如果当前UI还没有显示卡牌 或者是UI显示的卡牌数和当前当前回合能选择的树还一样 比如一轮抽三张牌 但现在才显示了两张牌那就继续往下做刷新
        //第一次显示卡牌。当前卡牌数量发生变化。刷新 这样不会每帧销毁并重新创建卡牌。
        if (!displayedWaitingState || displayedOptionCount != options.Length)
        {
            RefreshCards(options);
        }
    }

    // 由UIManager在玩家完成选择后调用
    public void ClearAndHide()
    {
        ClearCards();
        displayedWaitingState = false;
        SetPanelVisible(false);
    }

    private void RefreshCards(DynamicBuffer<UpgradeCardOption> options)
    {
      
      //清空当前显示的卡牌
        ClearCards();
        //更新当前显示的卡牌数 小于等于3 说明当前回合只能从3张或更少中中抽一张
        displayedOptionCount = options.Length;
        displayedWaitingState = true;
        //展示面板;
        SetPanelVisible(true);

        //UI卡牌创建出来
        // 这里会根据 ECS 缓冲区动态创建卡牌。
        for (var index = 0; index < options.Length; index++)
        {
            var option = options[index];
            var card = Instantiate(cardPrefab, cardContainer);
            card.Initialize(index, GetCardName(option), GetCardDescription(option), SubmitSelection);
        }
    }

    private void SubmitSelection(int selectedIndex)
    {
        if (world == null || !world.IsCreated || playerQuery.IsEmptyIgnoreFilter)
        {
            return;
        }

        var playerEntity = playerQuery.GetSingletonEntity();
        if (!entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity))
        {
            return;
        }

        var choiceState = entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity);
        //玩家生成牌系统 在CardAuthoring中设置为true 所有如果确实生成了 那这里就会继续往下执行
        if (!choiceState.IsWaitingForSelection)
        {
            return;
        }

        var options = entityManager.GetBuffer<UpgradeCardOption>(playerEntity);
        if (selectedIndex < 0 || selectedIndex >= options.Length)
        {
            return;
        }
        //将玩家选中的卡牌索引写入玩家升级选择状态 由系统进行处理
        choiceState.SelectedIndex = selectedIndex;
        entityManager.SetComponentData(playerEntity, choiceState);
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

        displayedOptionCount = -1;
    }

    private void SetPanelVisible(bool visible)
    {
        upgradeCardPanel.SetActive(visible);
    }

    private static string GetCardName(UpgradeCardOption option)
    {
        var displayName = option.DisplayName.ToString();
        return string.IsNullOrEmpty(displayName) ? option.AttributeType.ToString() : displayName;
    }

    private static string GetCardDescription(UpgradeCardOption option)
    {
        var description = option.Description.ToString();
        return string.IsNullOrEmpty(description)
            ? $"{option.AttributeType} +{option.AttributeValue:0.##}"
            : description;
    }

    private void OnDestroy()
    {
        if (world != null && world.IsCreated)
        {
            playerQuery.Dispose();
        }
    }
}
