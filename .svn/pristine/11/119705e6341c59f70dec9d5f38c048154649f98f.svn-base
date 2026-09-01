using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

// 商店牌堆的抽取和玩家购买流程。
// UI 只写入 PlayerShopCommand，真正的金币校验、卡牌效果和波次放行都在这里完成。
#region System阶段
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PlayerUpgradeSelectionSystem))]
public partial struct PlayerShopSystem : ISystem
{
    private const int ShopOptionCount = 4;
    private const int MaxWeaponSlots = 6;
    private const int MaxItemSlots = 10;

    public void OnUpdate(ref SystemState state)
    {
      // 商店联机协议尚未接入；联机阶段由服务端属性结算先暂停在本波，避免本地商店提前修改 ECS。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var networkIdentity) &&
            networkIdentity.IsValid)
        {
            return;
        }

      //先找到玩家和波次实体
        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity) ||
            !SystemAPI.TryGetSingletonEntity<EnemyWaveData>(out var waveEntity))
        {
            return;
        }

        //确认玩家拥有商店所需的组件
        var entityManager = state.EntityManager;
        if (!entityManager.HasComponent<PlayerShopState>(playerEntity) ||
            !entityManager.HasComponent<PlayerShopCommand>(playerEntity) ||
            !entityManager.HasComponent<PlayerShopRefreshState>(playerEntity))
        {
            return;
        }

        var waveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
        var shopState = entityManager.GetComponentData<PlayerShopState>(playerEntity);
        var command = entityManager.GetComponentData<PlayerShopCommand>(playerEntity);
        var waveBuffer = entityManager.GetBuffer<EnemyWaveDefinition>(waveEntity);

      //商店只在波次结束后工作
        if (waveState.IsFinished || !waveState.IsWaveEnded ||
            waveState.CurrentWaveIndex < 0 ||
            waveState.CurrentWaveIndex >= waveBuffer.Length)
        {
            return;
        }

        //判断属性升级是否没有完成（如果玩家有升级的话）
        var hasPendingUpgrade = entityManager.HasComponent<PlayerUpgradeState>(playerEntity) &&
            entityManager.GetComponentData<PlayerUpgradeState>(playerEntity).PendingSelections > 0;
        var waitingForUpgrade = entityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity) &&
            entityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity).IsWaitingForSelection;

        // 属性升级面板结束后，商店才会打开；没有升级时直接进入这里。
        if (!hasPendingUpgrade && !waitingForUpgrade && !shopState.IsReadyToContinue &&
            (!shopState.IsOpen || shopState.WaveNumber != waveState.CurrentWaveNumber))
        {
            PrepareShopForWave(playerEntity, waveState.CurrentWaveNumber, entityManager);
            shopState = entityManager.GetComponentData<PlayerShopState>(playerEntity);

            // 先完成本波补牌，再通知 UI 打开面板。
            // 这样 UI 第一次读取商店状态时就能拿到完整的卡牌 Buffer，
            // 而不是先显示一个空面板，等玩家手动刷新才出现卡牌。
            if (entityManager.GetBuffer<ShopCardOption>(playerEntity).Length > 0)
            {
                UIManager.Instance?.ShowPanel(UiPanelId.Shop);
            }
            else
            {
                Debug.LogWarning("商店牌堆没有可抽取的武器或道具卡，商店面板不会打开。");
            }
        }

        if (hasPendingUpgrade || waitingForUpgrade || !shopState.IsOpen)
        {
            return;
        }


        //处理商店指令
        if (command.HasRefresh)
        {
            command.HasRefresh = false;
            RefreshShop(playerEntity, ref state);
        }

        if (command.HasLockToggle)
        {
            command.HasLockToggle = false;
            ToggleLock(playerEntity, command.LockIndex, entityManager);
        }

        if (command.HasPurchase)
        {
            var purchaseIndex = command.PurchaseIndex;
            command.HasPurchase = false;
            PurchaseCard(playerEntity, purchaseIndex, ref state);
        }

        if (command.ContinueRequested)
        {
            command.ContinueRequested = false;
            shopState = entityManager.GetComponentData<PlayerShopState>(playerEntity);
            shopState.IsOpen = false;
            shopState.IsReadyToContinue = true;
            entityManager.SetComponentData(playerEntity, shopState);

            // ButtonGoNext 是玩家的明确继续指令，点击后直接结束当前波次等待。
            var currentWaveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
            currentWaveState.WaveClearTimer = waveBuffer[waveState.CurrentWaveIndex].WaveClearDelay;
            entityManager.SetComponentData(waveEntity, currentWaveState);
            UIManager.Instance?.HidePanel(UiPanelId.Shop);
        }

        entityManager.SetComponentData(playerEntity, command);
    }

    //每波次结束第一次打开商店调用该方法
    private static void PrepareShopForWave(
        Entity playerEntity,
        int waveNumber,
        EntityManager entityManager)
    {
      //打开商店 先获取三个信息
        var shopState = entityManager.GetComponentData<PlayerShopState>(playerEntity);//商店是否打开、是否允许进入下一波
        var refreshState = entityManager.GetComponentData<PlayerShopRefreshState>(playerEntity);//当前刷新费用、刷新次数
        var options = entityManager.GetBuffer<ShopCardOption>(playerEntity);//当前商店显示的卡牌

        // 上一波锁定但未购买的牌继续保留；普通未锁定牌重新抽取。
        //只移除未锁定的牌 这是牌为什么刷新后能样一直留存的原因
        for (var index = options.Length - 1; index >= 0; index--)
        {
            if (!options[index].IsLocked)
            {
                options.RemoveAt(index);
            }
        }

        //重置刷新费用
        refreshState.CurrentCost = math.max(1, refreshState.BaseCost);
        refreshState.RefreshCount = 0;
        refreshState.WaveNumber = waveNumber;
        //标记商店为打开 记录当前商店状态信息
        shopState.IsOpen = true;
        shopState.IsReadyToContinue = false;
        shopState.WaveNumber = waveNumber;
        //写回Ecs
        entityManager.SetComponentData(playerEntity, refreshState);
        entityManager.SetComponentData(playerEntity, shopState);

        //补充卡牌
        FillShopOptions(playerEntity, options, entityManager, waveNumber);
    }

    private static void RefreshShop(Entity playerEntity, ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var refreshState = entityManager.GetComponentData<PlayerShopRefreshState>(playerEntity);
        var playerGold = entityManager.GetComponentData<PlayerGold>(playerEntity);
        var cost = math.max(1, refreshState.CurrentCost);
        if (playerGold.Value < cost)
        {
            return;
        }

        playerGold.Value -= cost;
        refreshState.RefreshCount++;
        refreshState.CurrentCost = cost > int.MaxValue / 2 ? int.MaxValue : cost * 2;
        entityManager.SetComponentData(playerEntity, playerGold);
        entityManager.SetComponentData(playerEntity, refreshState);

        var options = entityManager.GetBuffer<ShopCardOption>(playerEntity);
        for (var index = options.Length - 1; index >= 0; index--)
        {
            if (!options[index].IsLocked)
            {
                options.RemoveAt(index);
            }
        }

        //刷新后填好新的牌
        FillShopOptions(
            playerEntity,
            options,
            entityManager,
            refreshState.WaveNumber,
            (uint)(Time.frameCount * 2654435761u + refreshState.RefreshCount));
    }

    //处理购买卡牌
    private static void PurchaseCard(Entity playerEntity, int index, ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var options = entityManager.GetBuffer<ShopCardOption>(playerEntity);
        if (index < 0 || index >= options.Length)
        {
            return;
        }

        var card = options[index];
        var gold = entityManager.GetComponentData<PlayerGold>(playerEntity);
        if (gold.Value < card.Price || !HasAvailableSlot(playerEntity, card, entityManager))
        {
            return;
        }

        // 先移除商店选项，只保留 card 值副本。
        // 武器首次购买可能会给玩家实体添加组件，引发 ECS 结构变化；
        // 如果此时仍持有并继续使用旧 DynamicBuffer，就会访问失效句柄。
        options.RemoveAt(index);

        gold.Value -= card.Price;
        entityManager.SetComponentData(playerEntity, gold);

        var option = ToUpgradeCardOption(card);
        CardEffect.ApplyEffect(playerEntity, option, ref state);
        AddOwnedCard(playerEntity, card, entityManager);

        // 效果应用可能发生结构变化，因此这里必须重新获取商店 Buffer。
        options = entityManager.GetBuffer<ShopCardOption>(playerEntity);

        // 购买后补一张未锁定牌，避免商店区域出现空位。
        FillShopOptions(
            playerEntity,
            options,
            entityManager,
            entityManager.GetComponentData<PlayerShopState>(playerEntity).WaveNumber);
    }

    //处理购买锁定
    private static void ToggleLock(Entity playerEntity, int index, EntityManager entityManager)
    {
        var options = entityManager.GetBuffer<ShopCardOption>(playerEntity);
        if (index < 0 || index >= options.Length)
        {
            return;
        }

        var option = options[index];
        option.IsLocked = !option.IsLocked;
        options[index] = option;
    }

    //判断是否有可用栏位
    private static bool HasAvailableSlot(
        Entity playerEntity,
        ShopCardOption card,
        EntityManager entityManager)
    {
        var owned = entityManager.GetBuffer<PlayerOwnedCard>(playerEntity);
        if (card.EffectType == UpgradeCardEffectType.Weapon)
        {
            // 已有武器再次购买属于升级，不额外占用武器栏位。
            if (WeaponCardEffectRegistry.HasWeapon(playerEntity, card.WeaponId.ToString(), entityManager))
            {
                return true;
            }

            var weaponCount = 0;
            for (var index = 0; index < owned.Length; index++)
            {
                if (owned[index].EffectType == UpgradeCardEffectType.Weapon)
                {
                    weaponCount++;
                }
            }

            return weaponCount < MaxWeaponSlots;
        }

        var itemCount = 0;
        for (var index = 0; index < owned.Length; index++)
        {
            if (owned[index].EffectType == UpgradeCardEffectType.Item)
            {
                itemCount++;
            }
        }

        return itemCount < MaxItemSlots;
    }

    //添加已购买的卡牌到玩家的已购买卡牌列表
    private static void AddOwnedCard(
        Entity playerEntity,
        ShopCardOption card,
        EntityManager entityManager)
    {
        var owned = entityManager.GetBuffer<PlayerOwnedCard>(playerEntity);
        //判断是否已购买过相同武器
        if (card.EffectType == UpgradeCardEffectType.Weapon)
        {
            for (var index = 0; index < owned.Length; index++)
            {
                if (owned[index].EffectType == UpgradeCardEffectType.Weapon &&
                    owned[index].DisplayName.Equals(card.DisplayName))
                {
                    return;
                }
            }
        }

        owned.Add(new PlayerOwnedCard
        {
            EffectType = card.EffectType,
            CardId = card.CardId,
            DisplayName = card.DisplayName,
            CardConfigEntity = card.CardConfigEntity,
        });
    }

    private static void FillShopOptions(
        Entity playerEntity,
        DynamicBuffer<ShopCardOption> options,
        EntityManager entityManager,
        int waveNumber,
        uint seed = 0)
    {
      //读取完整卡池
        var cardPool = entityManager.GetBuffer<UpgradeCardPoolEntry>(playerEntity);
        //创建可抽取索引列表 创建的是一个整数列表 根据索引表示哪些卡可以被抽到
        var available = new NativeList<int>(cardPool.Length, Allocator.Temp);
        
        //过滤非商店牌和重复牌
        for (var index = 0; index < cardPool.Length; index++)
        {
          //如果不是商店牌或商店内已有这个牌 直接跳过
            if (cardPool[index].PoolType != UpgradeCardPoolType.Shop ||
                ContainsCard(options, cardPool[index].CardId))
            {
                continue;
            }

            available.Add(index);
        }

        //创建随机数生成器
        seed = seed == 0 ? (uint)(waveNumber * 92821 + options.Length + 1) : seed;
        var random = new Unity.Mathematics.Random(seed == 0 ? 1u : seed);
        //一直抽牌直到抽到四张
        while (options.Length < ShopOptionCount && available.Length > 0)
        {
            var availableIndex = random.NextInt(available.Length);
            var poolCard = cardPool[available[availableIndex]];
            available.RemoveAtSwapBack(availableIndex);
            options.Add(ToShopCardOption(poolCard));
        }

        available.Dispose();
    }

    private static bool ContainsCard(DynamicBuffer<ShopCardOption> options, FixedString64Bytes cardId)
    {
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].CardId.Equals(cardId))
            {
                return true;
            }
        }

        return false;
    }

    private static ShopCardOption ToShopCardOption(UpgradeCardPoolEntry card)
    {
        return new ShopCardOption
        {
            EffectType = card.EffectType,
            AttributeType = card.AttributeType,
            AttributeValue = card.AttributeValue,
            Price = math.max(0, card.Price),
            IsLocked = false,
            CardId = card.CardId,
            DisplayName = card.DisplayName,
            Description = card.Description,
            ItemDescription = card.ItemDescription,
            WeaponId = card.WeaponId,
            CardConfigEntity = card.CardConfigEntity,
            WeaponBaseDescription = card.WeaponBaseDescription,
            WeaponUpgradeDescription = card.WeaponUpgradeDescription,
        };
    }

    private static UpgradeCardOption ToUpgradeCardOption(ShopCardOption card)
    {
        return new UpgradeCardOption
        {
            EffectType = card.EffectType,
            AttributeType = card.AttributeType,
            AttributeValue = card.AttributeValue,
            Price = card.Price,
            CardId = card.CardId,
            DisplayName = card.DisplayName,
            Description = card.Description,
            ItemDescription = card.ItemDescription,
            WeaponId = card.WeaponId,
            CardConfigEntity = card.CardConfigEntity,
            WeaponBaseDescription = card.WeaponBaseDescription,
            WeaponUpgradeDescription = card.WeaponUpgradeDescription,
        };
    }
}
#endregion

// 给商店 UI 使用的命令入口，避免 View 直接修改 ECS 业务状态。
public static class PlayerShopCommands
{
    public static void RequestPurchase(Entity playerEntity, int index, EntityManager entityManager)
    {
        if (!entityManager.HasComponent<PlayerShopCommand>(playerEntity)) return;
        var command = entityManager.GetComponentData<PlayerShopCommand>(playerEntity);
        command.PurchaseIndex = index;
        command.HasPurchase = true;
        entityManager.SetComponentData(playerEntity, command);
    }

    public static void RequestRefresh(Entity playerEntity, EntityManager entityManager)
    {
        if (!entityManager.HasComponent<PlayerShopCommand>(playerEntity)) return;
        var command = entityManager.GetComponentData<PlayerShopCommand>(playerEntity);
        command.HasRefresh = true;
        entityManager.SetComponentData(playerEntity, command);
    }

    public static void ToggleLock(Entity playerEntity, int index, EntityManager entityManager)
    {
        if (!entityManager.HasComponent<PlayerShopCommand>(playerEntity)) return;
        var command = entityManager.GetComponentData<PlayerShopCommand>(playerEntity);
        command.LockIndex = index;
        command.HasLockToggle = true;
        entityManager.SetComponentData(playerEntity, command);
    }

    public static void RequestContinue(Entity playerEntity, EntityManager entityManager)
    {
        if (!entityManager.HasComponent<PlayerShopCommand>(playerEntity)) return;
        var command = entityManager.GetComponentData<PlayerShopCommand>(playerEntity);
        command.ContinueRequested = true;
        entityManager.SetComponentData(playerEntity, command);
    }
}
