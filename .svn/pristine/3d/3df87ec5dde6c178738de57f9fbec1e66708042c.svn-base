using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;

// 属性升级面板的 ECS-to-UI Bridge。
// 负责读取属性牌选项和玩家金币，并处理选卡、刷新两个 UI 命令。
public sealed class UpgradeAttrPanelBridge : MonoBehaviour
{
    [SerializeField] private UpgradeAttrPanelView view;

    private UpgradeAttrPanelViewModel viewModel;
    private World world;
    private EntityQuery playerQuery;
    private bool queryCreated;

    // 属性卡预制体由 UIManager 从 YooAsset 加载后注入。
    public void Configure(GameObject cardPrefab)
    {
        view ??= GetComponent<UpgradeAttrPanelView>();
        view?.Configure(cardPrefab);
    }

    private void Awake()
    {
        view ??= GetComponent<UpgradeAttrPanelView>();
        viewModel = new UpgradeAttrPanelViewModel();
        view?.Bind(viewModel);
        viewModel.SelectionRequested += SubmitSelection;
        viewModel.RefreshRequested += RefreshCards;
    }

    // UIManager 和 ECS 生成系统在待选升级出现时调用。
    public void ShowFromEcs()
    {
        RefreshFromEcs(true);
    }

    public void HidePanel()
    {
        RefreshFromEcs(false);
    }

    private void SubmitSelection(int selectedIndex)
    {
        if (!TryGetPlayer(out var playerEntity))
        {
            return;
        }

        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity))
        {
            return;
        }

        var choiceState = entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity);
        if (!choiceState.IsWaitingForSelection || choiceState.SelectedIndex >= 0)
        {
            return;
        }

        var options = entityManager.GetBuffer<UpgradeCardOption>(playerEntity);
        if (selectedIndex < 0 || selectedIndex >= options.Length)
        {
            return;
        }

        choiceState.SelectedIndex = selectedIndex;
        entityManager.SetComponentData(playerEntity, choiceState);
    }

    private void RefreshCards()
    {
        if (!TryGetPlayer(out var playerEntity))
        {
            return;
        }

        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity) ||
            !entityManager.HasComponent<PlayerUpgradeRefreshState>(playerEntity) ||
            !entityManager.HasComponent<PlayerGold>(playerEntity))
        {
            return;
        }

        var choiceState = entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity);
        if (!choiceState.IsWaitingForSelection)
        {
            return;
        }

        var refreshState = entityManager.GetComponentData<PlayerUpgradeRefreshState>(playerEntity);
        var playerGold = entityManager.GetComponentData<PlayerGold>(playerEntity);
        var cost = refreshState.CurrentCost < 1 ? 1 : refreshState.CurrentCost;
        if (playerGold.Value < cost)
        {
            return;
        }

        playerGold.Value -= cost;
        refreshState.RefreshCount++;
        refreshState.CurrentCost = cost > int.MaxValue / 2 ? int.MaxValue : cost * 2;
        entityManager.SetComponentData(playerEntity, playerGold);
        entityManager.SetComponentData(playerEntity, refreshState);

        var options = entityManager.GetBuffer<UpgradeCardOption>(playerEntity);
        var cardPool = entityManager.GetBuffer<UpgradeCardPoolEntry>(playerEntity);
        var seed = (uint)(Time.frameCount * 2654435761u + (uint)refreshState.RefreshCount);
        UpgradeCardOptionUtility.DrawAttributeOptions(options, cardPool, seed);
        RefreshFromEcs(true);
    }

    private void RefreshFromEcs(bool visible)
    {
        if (!TryGetPlayer(out var playerEntity))
        {
            viewModel?.SetState(null, 1, 0, false);
            return;
        }

        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity) ||
            !entityManager.HasComponent<PlayerGold>(playerEntity) ||
            !entityManager.HasComponent<PlayerUpgradeRefreshState>(playerEntity))
        {
            viewModel?.SetState(null, 1, 0, false);
            return;
        }

        var choiceState = entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity);
        var playerGold = entityManager.GetComponentData<PlayerGold>(playerEntity);
        var refreshState = entityManager.GetComponentData<PlayerUpgradeRefreshState>(playerEntity);
        var models = new List<UpgradeCardViewModel>();
        if (choiceState.IsWaitingForSelection)
        {
            var options = entityManager.GetBuffer<UpgradeCardOption>(playerEntity);
            for (var index = 0; index < options.Length; index++)
            {
                var option = options[index];
                models.Add(new UpgradeCardViewModel(
                    option.CardId.ToString(),
                    GetCardIcon(option, entityManager),
                    GetCardName(option),
                    CardDescriptionReplace.GetCardDescription(option),
                    string.Empty,
                    string.Empty,
                    false,
                    false));
            }
        }
        // 刷新状态
        viewModel?.SetState(
            models,
            refreshState.CurrentCost,
            playerGold.Value,
            visible && choiceState.IsWaitingForSelection);
    }

    private bool TryGetPlayer(out Entity playerEntity)
    {
        playerEntity = Entity.Null;
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                return false;
            }

            playerQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<PlayerTag>());
            queryCreated = true;
        }

        return playerQuery.TryGetSingletonEntity<PlayerTag>(out playerEntity);
    }

    private static string GetCardName(UpgradeCardOption option)
    {
        var displayName = option.DisplayName.ToString();
        return string.IsNullOrEmpty(displayName)
            ? option.AttributeType.ToString()
            : displayName;
    }

    private static UnityEngine.Sprite GetCardIcon(UpgradeCardOption option, EntityManager entityManager)
    {
        if (option.CardConfigEntity == Entity.Null ||
            !entityManager.Exists(option.CardConfigEntity) ||
            !entityManager.HasComponent<CardPresentationConfig>(option.CardConfigEntity))
        {
            return null;
        }

        return entityManager.GetComponentData<CardPresentationConfig>(option.CardConfigEntity).Icon.Value;
    }

    private void OnDestroy()
    {
        if (viewModel != null)
        {
            viewModel.SelectionRequested -= SubmitSelection;
            viewModel.RefreshRequested -= RefreshCards;
        }

        view?.Unbind();
        viewModel?.Dispose();
        if (queryCreated && world != null && world.IsCreated)
        {
            playerQuery.Dispose();
        }

        queryCreated = false;
    }
}
