using System.Collections.Generic;
using Fantasy;
using Fantasy.Async;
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
    private bool networkSelectionInProgress;
    private bool networkRefreshInProgress;
    private int lastNetworkStateSignature;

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
        if (TryGetNetworkUpgrade(out var networkUpgrade))
        {
            RefreshFromNetwork(networkUpgrade);
            return;
        }

        RefreshFromEcs(true);
    }

    public void HidePanel()
    {
        RefreshFromEcs(false);
    }

    private void SubmitSelection(int selectedIndex)
    {
        if (TryGetNetworkUpgrade(out var networkUpgrade))
        {
            SubmitNetworkSelection(selectedIndex, networkUpgrade);
            return;
        }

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

    /// <summary>网络消息可能先于动态玩家实体到达，因此持续等待玩家生成后补一次面板数据。</summary>
    private void Update()
    {
        if (!TryGetNetworkUpgrade(out var snapshot))
        {
            return;
        }

        var signature = snapshot.WaveNumber * 31 + (snapshot.IsOpen ? 1 : 0);
        signature = signature * 31 + snapshot.Gold;
        signature = signature * 31 + snapshot.RefreshCost;
        signature = signature * 31 + snapshot.RefreshCount;
        foreach (var option in snapshot.Options)
        {
            signature = signature * 31 + option.CardId.GetHashCode();
        }
        if (signature == lastNetworkStateSignature)
        {
            return;
        }

        lastNetworkStateSignature = signature;
        RefreshFromNetwork(snapshot);
    }

    private void RefreshCards()
    {
        if (TryGetNetworkUpgrade(out var networkUpgrade))
        {
            if (!networkRefreshInProgress && networkUpgrade.IsOpen &&
                networkUpgrade.Gold >= networkUpgrade.RefreshCost)
            {
                RefreshNetworkCardsAsync().Coroutine();
            }

            return;
        }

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

    /// <summary>把服务端属性卡快照转换成现有属性卡 ViewModel。</summary>
    private void RefreshFromNetwork(NetworkUpgradeSnapshot snapshot)
    {
        if (!TryGetPlayer(out var playerEntity))
        {
            viewModel?.SetState(null, 1, 0, false);
            return;
        }

        var entityManager = world.EntityManager;
        var models = new List<UpgradeCardViewModel>();
        foreach (var networkOption in snapshot.Options)
        {
            var option = FindLocalCard(networkOption, playerEntity, entityManager);
            models.Add(new UpgradeCardViewModel(
                networkOption.CardId,
                GetCardIcon(option, entityManager),
                GetCardName(option),
                CardDescriptionReplace.GetCardDescription(option),
                string.Empty,
                string.Empty,
                false,
                false));
        }

        viewModel?.SetState(models, snapshot.RefreshCost, snapshot.Gold, snapshot.IsOpen);
    }

    /// <summary>向服务端提交属性刷新意图；金币和新卡牌以服务端响应为准。</summary>
    private async FTask RefreshNetworkCardsAsync()
    {
        networkRefreshInProgress = true;
        try
        {
            var manager = FantasyNetworkManager.Instance;
            if (manager == null)
            {
                return;
            }

            using var response = await manager.RefreshUpgradeCards();
            if (response == null || response.ErrorCode != 0)
            {
                Debug.LogWarning($"[FantasyNetUpgrade] 刷新失败: ErrorCode={response?.ErrorCode}");
                return;
            }

            manager.ApplyUpgradeRefresh(response);
            if (TryGetPlayer(out var playerEntity) && world.EntityManager.HasComponent<PlayerGold>(playerEntity))
            {
                var gold = world.EntityManager.GetComponentData<PlayerGold>(playerEntity);
                gold.Value = response.Gold;
                world.EntityManager.SetComponentData(playerEntity, gold);
            }

            lastNetworkStateSignature = int.MinValue;
        }
        finally
        {
            networkRefreshInProgress = false;
        }
    }

    /// <summary>提交服务端属性卡 ID，等待服务端返回权威运行属性。</summary>
    private void SubmitNetworkSelection(int selectedIndex, NetworkUpgradeSnapshot snapshot)
    {
        if (networkSelectionInProgress || selectedIndex < 0 || selectedIndex >= snapshot.Options.Count)
        {
            return;
        }

        networkSelectionInProgress = true;
        SubmitNetworkSelectionAsync(snapshot.Options[selectedIndex].CardId).Coroutine();
    }

    /// <summary>处理属性选择 RPC 结果，并把服务端数值应用到本地 ECS 表现层。</summary>
    private async FTask SubmitNetworkSelectionAsync(string cardId)
    {
        try
        {
            var manager = FantasyNetworkManager.Instance;
            if (manager == null)
            {
                return;
            }

            using var response = await manager.SelectUpgradeCard(cardId);
            if (response == null || response.ErrorCode != 0)
            {
                Debug.LogWarning($"[FantasyNetUpgrade] 属性卡选择失败: CardId={cardId}, ErrorCode={response?.ErrorCode}");
                return;
            }

            if (TryGetPlayer(out var playerEntity))
            {
                ApplyNetworkStats(playerEntity, response);
            }
        }
        finally
        {
            networkSelectionInProgress = false;
        }
    }

    /// <summary>把服务端返回的生命、移速和拾取数值写入当前客户端 ECS。</summary>
    private static void ApplyNetworkStats(Entity playerEntity, G2C_SelectUpgradeCardResponse response)
    {
        NetworkRuntimeStatsApplier.Apply(
            playerEntity,
            response.MaxHp,
            response.CurrentHp,
            response.MoveSpeed,
            response.PickupRange,
            response.PickupSpeed);
    }

    /// <summary>用本地烘焙卡牌补齐图标和描述，规则数值仍以服务端快照为准。</summary>
    private static UpgradeCardOption FindLocalCard(
        NetworkUpgradeOptionSnapshot networkOption,
        Entity playerEntity,
        EntityManager entityManager)
    {
        var option = new UpgradeCardOption
        {
            CardId = new Unity.Collections.FixedString64Bytes(networkOption.CardId),
            EffectType = (UpgradeCardEffectType)networkOption.EffectType,
            AttributeType = (UpgradeAttributeType)networkOption.AttributeType,
            AttributeValue = networkOption.AttributeValue,
        };

        if (!entityManager.HasBuffer<UpgradeCardPoolEntry>(playerEntity))
        {
            return option;
        }

        var pool = entityManager.GetBuffer<UpgradeCardPoolEntry>(playerEntity);
        foreach (var card in pool)
        {
            if (!card.CardId.ToString().Equals(networkOption.CardId, System.StringComparison.Ordinal))
            {
                continue;
            }

            option.DisplayName = card.DisplayName;
            option.Description = card.Description;
            option.CardConfigEntity = card.CardConfigEntity;
            break;
        }

        return option;
    }

    /// <summary>判断当前是否已经收到服务端属性结算状态。</summary>
    private static bool TryGetNetworkUpgrade(out NetworkUpgradeSnapshot snapshot)
    {
        var manager = FantasyNetworkManager.Instance;
        snapshot = manager?.Upgrade;
        return manager != null && manager.RoomId != 0 && snapshot != null;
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
