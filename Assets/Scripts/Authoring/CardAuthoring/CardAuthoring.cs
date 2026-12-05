using Unity.Entities;
using UnityEngine;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
//玩家升级时的卡牌脚本 挂在玩家身上
//负责 生成玩家升级出现的卡牌 以及消耗卡牌的逻辑

#region 组件
// 卡池分类：属性升级面板和商店面板使用不同牌堆。
public enum UpgradeCardPoolType : byte
{
  Attribute = 0,
  Shop = 1,
}

// 玩家当前升级选项
//升级卡选项组件 本轮升级能选的卡，例如从属性牌堆抽4张卡出来给玩家选
public struct UpgradeCardOption : IBufferElementData
{
  public UpgradeCardEffectType EffectType;
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
  public int Price;

  public FixedString64Bytes CardId;
  //卡牌显示名称
  public FixedString64Bytes DisplayName;
  //卡牌描述
  public FixedString128Bytes Description;

  //道具卡牌专用描述；道具效果暂时未实现，先保留独立数据入口。
  public FixedString512Bytes ItemDescription;

  public FixedString64Bytes WeaponId;
  public Entity CardConfigEntity;
  //武器卡牌上显示的基础和升级字段
  public FixedString512Bytes WeaponBaseDescription;
  public FixedString512Bytes WeaponUpgradeDescription;
}

// 烘焙后的卡牌池数据。
// PoolType=Attribute 供属性升级面板使用，PoolType=Shop 预留给武器道具商店。
public struct UpgradeCardPoolEntry : IBufferElementData
{
  public UpgradeCardPoolType PoolType;
  public UpgradeCardEffectType EffectType;
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
  public int Price;
    public FixedString64Bytes CardId;

  //卡牌显示名称
  public FixedString64Bytes DisplayName;
  //卡牌描述
  public FixedString128Bytes Description;

  //道具卡牌专用描述；与属性卡普通描述和武器描述分开保存。
  public FixedString512Bytes ItemDescription;

  public FixedString64Bytes WeaponId;
  public Entity CardConfigEntity;

  //武器卡牌上显示的基础和升级字段
  public FixedString512Bytes WeaponBaseDescription;
  public FixedString512Bytes WeaponUpgradeDescription;
}

// 玩家当前是否正在等待升级选择 以及选择的卡牌索引 由抽卡UI界面写入这个索引
public struct PlayerUpgradeChoiceState : IComponentData
{
  public bool IsWaitingForSelection;
  // -1 表示当前没有选择结果，索引范围由当前选项数量决定。
  public int SelectedIndex;
}

// 属性升级刷新状态。刷新费用由 ECS 保存，避免 UI 重建或场景切换时丢失金币规则。
public struct PlayerUpgradeRefreshState : IComponentData
{
  public int BaseCost;
  public int CurrentCost;
  public int RefreshCount;
  public int WaveNumber;
}

// 卡牌的 UI 展示配置。Sprite 不能直接放入普通 ECS 数值组件，
// 因此通过 UnityObjectRef 保留烘焙时的资源引用，Bridge 再转换给 Image。
public struct CardPresentationConfig : IComponentData
{
  public UnityObjectRef<Sprite> Icon;
  public int Price;
}

// 烘焙后保存道具卡的一条属性修改。一个 CardConfigEntity 可以拥有多条此 Buffer 元素。
public struct ItemAttributeEffect : IBufferElementData
{
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
}

// 商店当前显示的一张牌。锁定状态由玩家保留到后续波次。
public struct ShopCardOption : IBufferElementData
{
  public UpgradeCardEffectType EffectType;
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
  public int Price;
  public bool IsLocked;
  public FixedString64Bytes CardId;
  public FixedString64Bytes DisplayName;
  public FixedString128Bytes Description;
  public FixedString512Bytes ItemDescription;
  public FixedString64Bytes WeaponId;
  public Entity CardConfigEntity;
  public FixedString512Bytes WeaponBaseDescription;
  public FixedString512Bytes WeaponUpgradeDescription;
}

// 玩家商店面板的运行时状态。
public struct PlayerShopState : IComponentData
{
  public bool IsOpen;//商店是否打开
  public bool IsReadyToContinue;//玩家是否点击走向下一波
  public int WaveNumber;//当前商店属于哪一波的商店
}

// 商店刷新费用独立于属性升级刷新费用，每个波次第一次打开时重置。
public struct PlayerShopRefreshState : IComponentData
{
  public int BaseCost;
  public int CurrentCost;
  public int RefreshCount;
  public int WaveNumber;
}

// 购买和刷新使用命令组件，Bridge 只提交命令，系统负责校验和执行。
//UI界面点击卡牌 或者购买锁定等操作时不是直接向ECS发送指令 而是通过这个命令组件再加上Bridge传给ECS
public struct PlayerShopCommand : IComponentData
{
  public int PurchaseIndex;
  public int LockIndex;
  public bool HasPurchase;
  public bool HasLockToggle;
  public bool HasRefresh;
  public bool ContinueRequested;
}

// 已购买的武器或道具，用于商店下方的栏位展示。
public struct PlayerOwnedCard : IBufferElementData
{
  public UpgradeCardEffectType EffectType;//根据这个属性决定购买后是放到武器栏位还是道具栏位
  public FixedString64Bytes CardId;
  public FixedString64Bytes DisplayName;
  public Entity CardConfigEntity;
}
#endregion
#region Baker阶段
public class CardAuthoring : MonoBehaviour
{
  //TODO 卡牌放置处
  [Header("可用升级卡牌")]
  public List<UpgradeCardDefinition> UpgradeCards = new List<UpgradeCardDefinition>();

   [Header("基础刷新费用")]public int baseCost = 1;

  private class Baker : Baker<CardAuthoring>
  {
    public override void Bake(CardAuthoring authoring)
    {
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      AddComponent(entity, new PlayerUpgradeChoiceState
      {
        IsWaitingForSelection = false,
        SelectedIndex = -1,
      });
      AddComponent(entity, new PlayerUpgradeRefreshState
      {
        BaseCost = math.max(1, authoring.baseCost),
        CurrentCost = math.max(1, authoring.baseCost),
        RefreshCount = 0,
        WaveNumber = -1,
      });
      AddComponent(entity, new PlayerShopState
      {
        IsOpen = false,
        IsReadyToContinue = false,
        WaveNumber = -1,
      });
      AddComponent(entity, new PlayerShopRefreshState
      {
        BaseCost = 1,
        CurrentCost = 1,
        RefreshCount = 0,
        WaveNumber = -1,
      });
      AddComponent(entity, new PlayerShopCommand());

      //将自定义的SO卡牌放入Buffer中
      AddBuffer<UpgradeCardOption>(entity);
      AddBuffer<ShopCardOption>(entity);
      AddBuffer<PlayerOwnedCard>(entity);
      var cardPool = AddBuffer<UpgradeCardPoolEntry>(entity);
      var playerAuthoring = authoring.GetComponent<PlayerAuthoring>();
      var weaponAndBulletSO = playerAuthoring == null ? null : playerAuthoring.WeaponAndBulletSO;
      foreach (var card in authoring.UpgradeCards)
      {
        if (card == null)
        {
          continue;
        }

        WeaponDefinitionSO weaponDefinition = null;
        ShotgunWeaponDefinitionSO shotgunDefinition = null;
        ShotgunWeaponUpgradeDefinitionSO shotgunUpgrade = null;
        StraightBulletWeaponDefinitionSO straightDefinition = null;
        CircleBulletWeaponDefinitionSO circleDefinition = null;
        AreaBulletWeaponDefinitionSO areaDefinition = null;
        StraightBulletWeaponUpgradeDefinitionSO straightUpgrade = null;
        CircleBulletWeaponUpgradeDefinitionSO circleUpgrade = null;
        AreaBulletWeaponUpgradeDefinitionSO areaUpgrade = null;
        var weaponBulletPrefab = Entity.Null;
        var cardConfigEntity = Entity.Null;

        if (card.EffectType == UpgradeCardEffectType.Weapon)
        {
          weaponDefinition = card.WeaponDefinition;
          if (weaponDefinition == null)
          {
            Debug.LogWarning($"武器卡 {card.CardId} 缺少武器配置引用。", card);
          }
          else
          {
            if (weaponAndBulletSO == null)
            {
              Debug.LogWarning($"武器卡 {card.CardId} 无法读取 WeaponAndBulletSO。", card);
            }
            else if (weaponAndBulletSO.GetWeaponDefinition(weaponDefinition.WeaponId) == null)
            {
              Debug.LogWarning($"武器卡 {card.CardId} 的武器配置未加入 WeaponAndBulletSO。", card);
            }

            if (weaponDefinition.BulletAuthoring == null)
            {
              Debug.LogWarning($"武器卡 {card.CardId} 的武器配置缺少预制体。", card);
            }
            else
            {
              weaponBulletPrefab = GetEntity(
                weaponDefinition.BulletAuthoring.gameObject,
                TransformUsageFlags.Dynamic);
            }
#region 武器卡牌实体初始化
            //如果这个 weponDefinition本身是直线子弹武器 那as 直线子弹是有效的不为空 但是 as成CircleBulletWeaponDefinitionSO 会为空
            shotgunDefinition = weaponDefinition as ShotgunWeaponDefinitionSO;
            shotgunUpgrade = card.WeaponUpgradeDefinition as ShotgunWeaponUpgradeDefinitionSO;
            straightDefinition = weaponDefinition as StraightBulletWeaponDefinitionSO;
            circleDefinition = weaponDefinition as CircleBulletWeaponDefinitionSO;
            areaDefinition = weaponDefinition as AreaBulletWeaponDefinitionSO;
            straightUpgrade = card.WeaponUpgradeDefinition as StraightBulletWeaponUpgradeDefinitionSO;
            circleUpgrade = card.WeaponUpgradeDefinition as CircleBulletWeaponUpgradeDefinitionSO;
            areaUpgrade = card.WeaponUpgradeDefinition as AreaBulletWeaponUpgradeDefinitionSO;

            //临时创建卡牌实体 用于存储武器专属配置
            cardConfigEntity = CreateAdditionalEntity(TransformUsageFlags.None,entityName: $"CardConfig_{card.CardId}");
            AddComponent(cardConfigEntity, new WeaponCardConfig
            {
              WeaponId = new FixedString64Bytes(weaponDefinition.WeaponId ?? string.Empty),
              WeaponBulletPrefab = weaponBulletPrefab,
            });

            if (shotgunDefinition != null)
            {
              AddComponent(cardConfigEntity, new ShotgunWeaponCardConfig
              {
                BaseCooldown = math.max(0f, shotgunDefinition.WeaponCooldown),
                BaseDetectionSize = math.max(0f, shotgunDefinition.WeaponDetectionSize),
                BaseMoveSpeed = math.max(0f, shotgunDefinition.BulletMoveSpeed),
                BaseAttackDamage = math.max(0, shotgunDefinition.BulletAttackDamage),
                CooldownReduction = shotgunUpgrade == null ? 0f : math.max(0f, shotgunUpgrade.CooldownReduction),
                DetectionSizeBonus = shotgunUpgrade == null ? 0f : shotgunUpgrade.DetectionSizeBonus,
                BulletMoveSpeedBonus = shotgunUpgrade == null ? 0f : shotgunUpgrade.BulletMoveSpeedBonus,
                BulletAttackDamageBonus = shotgunUpgrade == null ? 0 : shotgunUpgrade.BulletAttackDamageBonus,
              });
            }
            else if (straightDefinition != null)
            {
              AddComponent(cardConfigEntity, new StraightBulletWeaponCardConfig
              {
                BaseCooldown = math.max(0f, straightDefinition.WeaponCooldown),
                BaseDetectionSize = math.max(0f, straightDefinition.WeaponDetectionSize),
                BaseMoveSpeed = math.max(0f, straightDefinition.BulletMoveSpeed),
                BaseAttackDamage = math.max(0, straightDefinition.BulletAttackDamage),
                CooldownReduction = straightUpgrade == null ? 0f : math.max(0f, straightUpgrade.CooldownReduction),
                DetectionSizeBonus = straightUpgrade == null ? 0f : straightUpgrade.DetectionSizeBonus,
                BulletMoveSpeedBonus = straightUpgrade == null ? 0f : straightUpgrade.BulletMoveSpeedBonus,
                BulletAttackDamageBonus = straightUpgrade == null ? 0 : straightUpgrade.BulletAttackDamageBonus,
              });
            }
            else if (circleDefinition != null)
            {
              AddComponent(cardConfigEntity, new CircleBulletWeaponCardConfig
              {
                BaseAttackDamage = math.max(0, circleDefinition.BulletAttackDamage),
                BaseRotationSpeed = math.max(0f, circleDefinition.WeaponRotationSpeed),
                BaseOrbitDistance = math.max(0f, circleDefinition.WeaponOrbitDistance),
                BaseOrbitCount = math.max(0, circleDefinition.WeaponOrbitCount),
                AttackDamageBonus = circleUpgrade == null ? 0 : circleUpgrade.AttackDamageBonus,
                RotationSpeedBonus = circleUpgrade == null ? 0f : circleUpgrade.RotationSpeedBonus,
                OrbitCountBonus = circleUpgrade == null ? 0 : circleUpgrade.OrbitCountBonus,
              });
            }
            else if (areaDefinition != null)
            {
              AddComponent(cardConfigEntity, new AreaBulletWeaponCardConfig
              {
                BaseAttackDamage = math.max(0, areaDefinition.AttackDamage),
                BaseCooldown = math.max(0f, areaDefinition.AttackCooldown),
                BaseRange = math.max(0f, areaDefinition.AttackRange),
                AttackDamageBonus = areaUpgrade == null ? 0 : areaUpgrade.AttackDamageBonus,
                CooldownReduction = areaUpgrade == null ? 0f : math.max(0f, areaUpgrade.CooldownReduction),
                RangeBonus = areaUpgrade == null ? 0f : areaUpgrade.RangeBonus,
              });
            }
            else
            {
              Debug.LogWarning($"武器卡 {card.CardId} 的武器配置类型暂不支持。", card);
            }
          }
        }
#endregion
        // 属性卡和道具卡没有武器专属配置实体，但仍然需要一个实体保存图标和售价。
        if (cardConfigEntity == Entity.Null)
        {
          cardConfigEntity = CreateAdditionalEntity(
            TransformUsageFlags.None,
            entityName: $"CardConfig_{card.CardId}");
        }

        AddComponent(cardConfigEntity, new CardPresentationConfig
        {
          Icon = card.Icon,
          Price = math.max(0, card.Price),
        });

        if (card.EffectType == UpgradeCardEffectType.Item)
        {
          var itemEffects = AddBuffer<ItemAttributeEffect>(cardConfigEntity);
          if (card.ItemEffects != null)
          {
            foreach (var effect in card.ItemEffects)
            {
              itemEffects.Add(new ItemAttributeEffect
              {
                AttributeType = effect.AttributeType,
                AttributeValue = effect.AttributeValue,
              });
            }
          }

          // 保留旧版单属性字段的兼容入口，避免已有道具资源在迁移前失效。
          if (itemEffects.Length == 0)
          {
            itemEffects.Add(new ItemAttributeEffect
            {
              AttributeType = card.AttributeType,
              AttributeValue = card.AttributeValue,
            });
            Debug.LogWarning(
              $"道具卡 {card.CardId} 未配置 ItemEffects，已回退使用旧版 AttributeType/AttributeValue。",
              card);
          }
        }

        var weaponId = weaponDefinition == null ? string.Empty : weaponDefinition.WeaponId ?? string.Empty;

        //初始化所有卡牌到卡牌池子里
        cardPool.Add(new UpgradeCardPoolEntry
        {
          PoolType = card.EffectType == UpgradeCardEffectType.Attribute
            ? UpgradeCardPoolType.Attribute
            : UpgradeCardPoolType.Shop,
          EffectType = card.EffectType,
          AttributeType = card.AttributeType,
          AttributeValue = card.AttributeValue,
          Price = math.max(0, card.Price),
          WeaponId = new FixedString64Bytes(weaponId),
          CardConfigEntity = cardConfigEntity,

            //从卡牌定义中拿基础描述和升级描述
          WeaponBaseDescription = new FixedString512Bytes(card.WeaponBaseDescription ?? string.Empty),
          WeaponUpgradeDescription = new FixedString512Bytes(card.WeaponUpgradeDescription ?? string.Empty),
          CardId = new FixedString64Bytes(card.CardId ?? string.Empty),
          DisplayName = new FixedString64Bytes(card.DisplayName ?? string.Empty),
          Description = new FixedString128Bytes(card.Description ?? string.Empty),
          ItemDescription = new FixedString512Bytes(card.ItemDescription ?? string.Empty),
        });
      }
    }

  }
}
#endregion
#region 系统阶段


// 为待处理的升级从 ScriptableObject 烘焙出的卡牌池生成选项
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PlayerUpgradeStateSystem))]
public partial struct PlayerUpgradeOptionGenerationSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 联机属性卡由服务端生成；本地系统只保留给单机使用，避免客户端自行抽出另一套结果。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var networkIdentity) &&
            networkIdentity.IsValid)
        {
            return;
        }

        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
        {
            return;
        }

        // 升级只在当前波次结束后生成卡牌并展示面板，波次进行中只累计待选择次数。
        if (!SystemAPI.TryGetSingletonEntity<EnemyWaveData>(out var waveEntity))
        {
            return;
        }

        var waveState = SystemAPI.GetComponent<EnemyWaveState>(waveEntity);
        // 最后一波胜利时波次系统会同时设置 IsWaveEnded 和 IsFinished。
        // IsFinished 代表本局已经结束，不能再生成属性卡或打开升级面板。
        if (!waveState.IsWaveEnded || waveState.IsFinished)
        {
            return;
        }

        //获取本次升级能选择的卡牌数
        var upgradeState = SystemAPI.GetComponentRW<PlayerUpgradeState>(playerEntity);
        //获取玩家当前是否正在等待升级选择
        var choiceState = SystemAPI.GetComponentRW<PlayerUpgradeChoiceState>(playerEntity);
        if (choiceState.ValueRO.IsWaitingForSelection || upgradeState.ValueRO.PendingSelections <= 0)
        {
            return;
        }
        // 获取统一卡池；本阶段只从其中筛选 Attribute 类型牌，武器/道具留给 ShopPanel。
        var cardPool = SystemAPI.GetBuffer<UpgradeCardPoolEntry>(playerEntity);
        if (cardPool.IsEmpty)
        {
            return;
        }
        // 获取升级卡选项组件，从属性牌堆抽四张牌出来给玩家选择。
        var options = SystemAPI.GetBuffer<UpgradeCardOption>(playerEntity);
        var refreshState = SystemAPI.GetComponentRW<PlayerUpgradeRefreshState>(playerEntity);
        // 新波次第一次出现升级面板时重置刷新费用；同一波的多次升级选择不重置。
        if (refreshState.ValueRO.WaveNumber != waveState.CurrentWaveNumber)
        {
            refreshState.ValueRW.CurrentCost = math.max(1, refreshState.ValueRO.BaseCost);
            refreshState.ValueRW.RefreshCount = 0;
            refreshState.ValueRW.WaveNumber = waveState.CurrentWaveNumber;
        }

        var optionCount = UpgradeCardOptionUtility.DrawAttributeOptions(
            options,
            cardPool,
            (uint)(SystemAPI.Time.ElapsedTime * 1000f) + (uint)refreshState.ValueRO.RefreshCount + 1u);
        if (optionCount <= 0)
        {
            Debug.LogWarning("属性卡牌池为空，无法生成 UpgradeAttrPanel 选项。");
            return;
        }
        choiceState.ValueRW.SelectedIndex = -1;
        //设置玩家当前正在等待升级选择
        choiceState.ValueRW.IsWaitingForSelection = true;

        //显示升级卡牌面板
        if (UIManager.Instance != null)
        {
          UIManager.Instance.ShowPanel(UiPanelId.UpgradeSelection);
        }
    }
}

// 消费玩家选择的一张卡，并准备下一轮升级选择 玩家在点击卡牌后触发该系统进行消费
//玩家点击卡牌后将卡牌的Index赋值给玩家当前选择的索引 然后由该系统进行消费 给玩家来加成
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PlayerUpgradeOptionGenerationSystem))]
public partial struct PlayerUpgradeSelectionSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 联机选择通过 C2G_SelectUpgradeCardRequest 由服务端校验和应用。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var networkIdentity) &&
            networkIdentity.IsValid)
        {
            return;
        }

        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
        {
            return;
        }

        var choiceState = SystemAPI.GetComponentRW<PlayerUpgradeChoiceState>(playerEntity);
        if (!choiceState.ValueRO.IsWaitingForSelection)
        {
            return;
        }

        var options = SystemAPI.GetBuffer<UpgradeCardOption>(playerEntity);
        var selectedIndex = choiceState.ValueRO.SelectedIndex;
        if (selectedIndex < 0 || selectedIndex >= options.Length)
        {
            return;
        }

        var selectedCard = options[selectedIndex];

        // 先消费选项并释放当前查询句柄，再执行可能添加武器组件的结构变更。
        options.Clear();
        choiceState.ValueRW.IsWaitingForSelection = false;
        choiceState.ValueRW.SelectedIndex = -1;
        var upgradeState = SystemAPI.GetComponentRW<PlayerUpgradeState>(playerEntity);
        upgradeState.ValueRW.PendingSelections = math.max(0, upgradeState.ValueRO.PendingSelections - 1);

        // 应用卡牌效果；武器卡可能在这里给玩家 Entity 添加组件。
        CardEffect.ApplyEffect(playerEntity, selectedCard, ref state);

        // 只有本波所有升级选择都完成后才隐藏面板；还有待选择次数时继续刷新下一轮四选一。
        if (UIManager.Instance != null &&
            upgradeState.ValueRO.PendingSelections <= 0)
        {
          UIManager.Instance.HidePanel(UiPanelId.UpgradeSelection);
        }
    }
}


#endregion

#region 方法

#endregion
