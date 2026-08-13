using Unity.Entities;
using UnityEngine;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
//玩家升级时的卡牌脚本 挂在玩家身上
//负责 生成玩家升级出现的卡牌 以及消耗卡牌的逻辑

#region 组件
// 玩家当前升级选项
//升级卡选项组件 本轮升级能选的卡 比如从卡池中抽3张卡出来给玩家选
public struct UpgradeCardOption : IBufferElementData
{
  public UpgradeCardEffectType EffectType;
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
  public FixedString64Bytes CardId;
  //卡牌显示名称
  public FixedString64Bytes DisplayName;
  //卡牌描述
  public FixedString128Bytes Description;
}

// 烘焙后的属性卡牌池数据
//玩家拥有的全部卡池 可在Baker阶段接入
public struct UpgradeCardPoolEntry : IBufferElementData
{
  public UpgradeCardEffectType EffectType;
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;
  public FixedString64Bytes CardId;

  //卡牌显示名称
  public FixedString64Bytes DisplayName;
  //卡牌描述
  public FixedString128Bytes Description;
}

// 玩家当前是否正在等待升级选择 以及选择的卡牌索引 由抽卡UI界面写入这个索引
public struct PlayerUpgradeChoiceState : IComponentData
{
  public bool IsWaitingForSelection;
  // -1 表示当前没有选择结果，0-2 表示当前三选一中的索引
  public int SelectedIndex;
}
#endregion
#region Baker阶段
public class CardAuthoring : MonoBehaviour
{
  //TODO 卡牌放置处
  [Header("可用升级卡牌")]
  public List<UpgradeCardDefinition> UpgradeCards = new List<UpgradeCardDefinition>();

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

      //将自定义的SO卡牌放入Buffer中
      AddBuffer<UpgradeCardOption>(entity);
      var cardPool = AddBuffer<UpgradeCardPoolEntry>(entity);
      foreach (var card in authoring.UpgradeCards)
      {
        if (card == null || card.EffectType != UpgradeCardEffectType.Attribute)
        {
          continue;
        }

        cardPool.Add(new UpgradeCardPoolEntry
        {
          EffectType = card.EffectType,
          AttributeType = card.AttributeType,
          AttributeValue = card.AttributeValue,
          CardId = new FixedString64Bytes(card.CardId ?? string.Empty),
          DisplayName = new FixedString64Bytes(card.DisplayName ?? string.Empty),
          Description = new FixedString128Bytes(card.Description ?? string.Empty),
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
        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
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
        //获取所有卡牌池
        var cardPool = SystemAPI.GetBuffer<UpgradeCardPoolEntry>(playerEntity);
        if (cardPool.IsEmpty)
        {
            return;
        }
        //获取升级卡选项组件
        //从卡池中抽3张卡出来给玩家选
        var options = SystemAPI.GetBuffer<UpgradeCardOption>(playerEntity);
        options.Clear();
        //每轮抽卡最多三张
        var optionCount = math.min(3, cardPool.Length);
        var random = new Unity.Mathematics.Random((uint)(SystemAPI.Time.ElapsedTime * 1000f) + 1u);
        var availableIndices = new NativeList<int>(cardPool.Length, state.WorldUpdateAllocator);
        for (var cardIndex = 0; cardIndex < cardPool.Length; cardIndex++)
        {
            availableIndices.Add(cardIndex);
        }

        for (var index = 0; index < optionCount; index++)
        {
            // 每次抽取后移除对应索引，保证本轮不会重复出现同一张卡。
            var availableIndex = random.NextInt(availableIndices.Length);
            var cardPoolIndex = availableIndices[availableIndex];
            availableIndices.RemoveAtSwapBack(availableIndex);
            var card = cardPool[cardPoolIndex];
            options.Add(new UpgradeCardOption
            {
                EffectType = card.EffectType,
                AttributeType = card.AttributeType,
                AttributeValue = card.AttributeValue,
                CardId = card.CardId,
                DisplayName = card.DisplayName,
                Description = card.Description,
            });
        }
        choiceState.ValueRW.SelectedIndex = -1;
        //设置玩家当前正在等待升级选择
        choiceState.ValueRW.IsWaitingForSelection = true;
        
        //显示升级卡牌面板
        if (UIManager.Instance != null)
        {
          UIManager.Instance.ShowUpgradeCardPanel();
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

        //应用卡牌效果
        CardEffect.ApplyAttributeEffect(playerEntity, selectedCard, ref state);

        var upgradeState = SystemAPI.GetComponentRW<PlayerUpgradeState>(playerEntity);
        upgradeState.ValueRW.PendingSelections = math.max(0, upgradeState.ValueRO.PendingSelections - 1);

        options.Clear();
        choiceState.ValueRW.IsWaitingForSelection = false;
        choiceState.ValueRW.SelectedIndex = -1;
        
        //隐藏升级卡牌面板
        if (UIManager.Instance != null)
        {
          UIManager.Instance.HideUpgradeCardPanel();
        }
    }
}

 /*   // 卡牌选择系统只处理已经烘焙到卡池中的属性卡；武器卡等武器系统完成后再接入。
    private static void ApplyAttributeEffect(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        if (card.EffectType != UpgradeCardEffectType.Attribute)
        {
            return;
        }

        switch (card.AttributeType)
        {
            case UpgradeAttributeType.MoveSpeed:
                if (state.EntityManager.HasComponent<CharacterMoveSpeed>(playerEntity))
                {
                    var moveSpeed = state.EntityManager.GetComponentData<CharacterMoveSpeed>(playerEntity);
                    moveSpeed.Value = math.max(0f, moveSpeed.Value + card.AttributeValue);
                    state.EntityManager.SetComponentData(playerEntity, moveSpeed);
                }
                break;

            case UpgradeAttributeType.PickupRange:
            case UpgradeAttributeType.PickupSpeed:
                if (state.EntityManager.HasComponent<PlayerExpPickInfo>(playerEntity))
                {
                    var pickupInfo = state.EntityManager.GetComponentData<PlayerExpPickInfo>(playerEntity);
                    if (card.AttributeType == UpgradeAttributeType.PickupRange)
                    {
                        pickupInfo.AttractionRadius = math.max(0f, pickupInfo.AttractionRadius + card.AttributeValue);
                    }
                    else
                    {
                        pickupInfo.AttractionSpeed = math.max(0f, pickupInfo.AttractionSpeed + card.AttributeValue);
                    }

                    state.EntityManager.SetComponentData(playerEntity, pickupInfo);
                }
                break;

            case UpgradeAttributeType.MaxHealth:
                if (state.EntityManager.HasComponent<CharacterMaxHp>(playerEntity) &&
                    state.EntityManager.HasComponent<CharacterCurrentHp>(playerEntity))
                {
                    var maxHp = state.EntityManager.GetComponentData<CharacterMaxHp>(playerEntity);
                    var currentHp = state.EntityManager.GetComponentData<CharacterCurrentHp>(playerEntity);
                    maxHp.Value = math.max(0f, maxHp.Value + card.AttributeValue);
                    currentHp.Value = math.clamp(currentHp.Value + card.AttributeValue, 0f, maxHp.Value);
                    state.EntityManager.SetComponentData(playerEntity, maxHp);
                    state.EntityManager.SetComponentData(playerEntity, currentHp);
                }
                break;
        }
    }
}
*/
#endregion

#region 方法

#endregion
