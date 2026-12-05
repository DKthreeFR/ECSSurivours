using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

//玩家经验、等级和升级状态的 Authoring，以及经验球拾取系统。
#region 组件
// 玩家当前拥有的经验值
public struct PlayerExperience : IComponentData
{
    public float Value;
}

public struct PlayerExpPickInfo : IComponentData
{
  public float AttractionRadius;
  public float PickupRadius;
  public float AttractionSpeed;
}

// 玩家等级进度
public struct PlayerLevelState : IComponentData
{
  public int Level;
  //下一等级额外需要的经验值
  public float ExperiencePerLevel;
  public float NextLevelExperience;
}

// 表示玩家有待处理的升级事件，供后续卡牌系统读取
public struct PlayerLevelUpEvent : IComponentData, IEnableableComponent
{
  public int PendingCount;
}

// 玩家待处理的升级选择状态 主要用于将PendingCount转换为升级选择次数
public struct PlayerUpgradeState : IComponentData
{
  public int PendingSelections;
}



#endregion
#region Baker阶段
public class ExperienceAndGoldPickupAuthoring : MonoBehaviour
{
 [Header("经验球吸取半径")] public float AttractionRadius = 5f;

 //小于这个时算作拾取到
  [Header("经验球拾取半径")] public float PickupRadius = 0.6f;
  [Header("经验球拾取速度")] public float AttractionSpeed = 8f;
  //第一次升级需要的经验值
  [Header("第一次升级需要的经验值")] public float FirstLevelExperience = 5f;
  [Header("下一等级额外需要的经验值")] public float ExperiencePerLevel = 5f;
  private class Baker : Baker<ExperienceAndGoldPickupAuthoring>
  {
    public override void Bake(ExperienceAndGoldPickupAuthoring authoring)
    {
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      AddComponent(entity, new PlayerExpPickInfo
      {
        AttractionRadius = authoring.AttractionRadius,
        PickupRadius = authoring.PickupRadius,
        AttractionSpeed = authoring.AttractionSpeed,
      });
      AddComponent(entity, new PlayerLevelState
      {
        Level = 1,
        ExperiencePerLevel = authoring.ExperiencePerLevel,
        NextLevelExperience = authoring.FirstLevelExperience,
      });
      //初始待升级等级为0
      AddComponent(entity, new PlayerLevelUpEvent
      {
        PendingCount = 0,
      });
      SetComponentEnabled<PlayerLevelUpEvent>(entity, false);
      AddComponent(entity, new PlayerUpgradeState
      {
        PendingSelections = 0,
      });
    
    }

   
  }
}
#endregion
#region System阶段
// 经验球吸附和拾取系统
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ExperienceDropSpawnSystem))]
public partial struct ExperiencePickupSystem : ISystem
{

    public void OnUpdate(ref SystemState state)
    {
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            return;
        }

        var expPickInfo = SystemAPI.GetComponentLookup<PlayerExpPickInfo>();
        
        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
        {
            return;
        }

        if (PlayerSettlementInputUtility.IsLocked(state.EntityManager, playerEntity) ||
            SystemAPI.IsComponentEnabled<CharacterDead>(playerEntity))
        {
            return;
        }

        var playerTransform = SystemAPI.GetComponent<LocalTransform>(playerEntity);
        var playerExperience = SystemAPI.GetComponentRW<PlayerExperience>(playerEntity);
        var destroyLookup = SystemAPI.GetComponentLookup<DestroyEntityFlag>();
        var ecbSystem = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);
        var deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (orbTransform, orbValue, orbEntity) in
                 SystemAPI.Query<RefRW<LocalTransform>, ExperienceOrbValue>().WithEntityAccess())
        {
            if (destroyLookup.HasComponent(orbEntity) && destroyLookup.IsComponentEnabled(orbEntity))
            {
                continue;
            }

            var offset = playerTransform.Position - orbTransform.ValueRO.Position;
            var distanceSq = math.lengthsq(offset);
            if (distanceSq > expPickInfo[playerEntity].AttractionRadius * expPickInfo[playerEntity].AttractionRadius)
            {
                continue;
            }

            if (distanceSq <= expPickInfo[playerEntity].PickupRadius * expPickInfo[playerEntity].PickupRadius)
            {
                playerExperience.ValueRW.Value += orbValue.Value;
                if (destroyLookup.HasComponent(orbEntity))
                {
                    ecb.SetComponentEnabled<DestroyEntityFlag>(orbEntity, true);
                }
                else
                {
                    ecb.DestroyEntity(orbEntity);
                }

                continue;
            }

            var direction = math.normalizesafe(offset);
            orbTransform.ValueRW.Position += direction * expPickInfo[playerEntity].AttractionSpeed * deltaTime;
        }
    }
}

// 金币吸附和拾取系统。
// 金币与经验球共享玩家的拾取范围和吸附速度，但只修改 PlayerGold，不修改 PlayerExperience。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ExperiencePickupSystem))]
public partial struct GoldPickupSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            return;
        }

        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity) ||
            !SystemAPI.HasComponent<PlayerGold>(playerEntity) ||
            !SystemAPI.HasComponent<PlayerExpPickInfo>(playerEntity))
        {
            return;
        }

        // 玩家死亡期间不吸附或拾取金币，避免死亡状态下资源继续改变。
        if (PlayerSettlementInputUtility.IsLocked(state.EntityManager, playerEntity)) return;
        if (SystemAPI.HasComponent<CharacterDead>(playerEntity) &&
            SystemAPI.IsComponentEnabled<CharacterDead>(playerEntity))
        {
            return;
        }

        var playerTransform = SystemAPI.GetComponent<LocalTransform>(playerEntity);
        var playerGold = SystemAPI.GetComponentRW<PlayerGold>(playerEntity);
        var pickupInfo = SystemAPI.GetComponent<PlayerExpPickInfo>(playerEntity);
        var destroyLookup = SystemAPI.GetComponentLookup<DestroyEntityFlag>();
        var ecbSystem = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);
        var deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (orbTransform, goldValue, orbEntity) in
                 SystemAPI.Query<RefRW<LocalTransform>, GoldOrbValue>().WithEntityAccess())
        {
            // 金币正常由 ExperienceDropSpawnSystem 动态添加 DestroyEntityFlag；
            // 这里仍保留 HasComponent 保护，避免调试场景中手动创建金币时发生异常。
            if (destroyLookup.HasComponent(orbEntity) &&
                destroyLookup.IsComponentEnabled(orbEntity))
            {
                continue;
            }

            var offset = playerTransform.Position - orbTransform.ValueRO.Position;
            var distanceSq = math.lengthsq(offset);
            var attractionRadius = math.max(0f, pickupInfo.AttractionRadius);
            var pickupRadius = math.max(0f, pickupInfo.PickupRadius);

            if (distanceSq > attractionRadius * attractionRadius)
            {
                continue;
            }

            if (distanceSq <= pickupRadius * pickupRadius)
            {
                playerGold.ValueRW.Value += math.max(0, goldValue.Value);
                if (destroyLookup.HasComponent(orbEntity))
                {
                    ecb.SetComponentEnabled<DestroyEntityFlag>(orbEntity, true);
                }
                else
                {
                    ecb.DestroyEntity(orbEntity);
                }
                continue;
            }

            var direction = math.normalizesafe(offset);
            orbTransform.ValueRW.Position +=
                direction * math.max(0f, pickupInfo.AttractionSpeed) * deltaTime;
        }
    }
}

//玩家升级系统
// 玩家经验达到阈值后升级
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ExperiencePickupSystem))]
public partial struct PlayerLevelSystem : ISystem
{

    public void OnUpdate(ref SystemState state)
    {
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            return;
        }

        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
        {
            return;
        }

        if (SystemAPI.IsComponentEnabled<CharacterDead>(playerEntity))
        {
            return;
        }

        var experience = SystemAPI.GetComponentRW<PlayerExperience>(playerEntity);
        var levelState = SystemAPI.GetComponentRW<PlayerLevelState>(playerEntity);

        //记录升级次数
        var levelUpEvent = SystemAPI.GetComponentRW<PlayerLevelUpEvent>(playerEntity);
        var didLevelUp = false;
        while (experience.ValueRO.Value >= levelState.ValueRO.NextLevelExperience)
        {
          //升级后减去当前花掉的当前斤经验值  
            experience.ValueRW.Value -= levelState.ValueRO.NextLevelExperience;
            levelState.ValueRW.Level++;
            levelState.ValueRW.NextLevelExperience += levelState.ValueRO.ExperiencePerLevel;
            levelUpEvent.ValueRW.PendingCount++;
            didLevelUp = true;
        }

        //如果升级了，设置事件为启用 后续根据该事件进行打开卡牌界面
        if (didLevelUp)
        {
            SystemAPI.SetComponentEnabled<PlayerLevelUpEvent>(playerEntity, true);
        }
    }
}

// 将升级事件转换为可供卡牌系统消费的待选择状态
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PlayerLevelSystem))]
public partial struct PlayerUpgradeStateSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            return;
        }

        if (!SystemAPI.TryGetSingletonEntity<PlayerTag>(out var playerEntity))
        {
            return;
        }

        var levelUpEvent = SystemAPI.GetComponentRW<PlayerLevelUpEvent>(playerEntity);
        if (!SystemAPI.IsComponentEnabled<PlayerLevelUpEvent>(playerEntity) ||
            levelUpEvent.ValueRO.PendingCount <= 0)
        {
            return;
        }

        var upgradeState = SystemAPI.GetComponentRW<PlayerUpgradeState>(playerEntity);
        upgradeState.ValueRW.PendingSelections += levelUpEvent.ValueRO.PendingCount;
        levelUpEvent.ValueRW.PendingCount = 0;
        SystemAPI.SetComponentEnabled<PlayerLevelUpEvent>(playerEntity, false);
    }
}


#endregion
