using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
//该脚本挂载到怪物身上，负责配置怪物死亡后的经验球和金币掉落。
#region 组件
// 经验球携带的经验值 创建时给球加上该组件并赋值
public struct ExperienceOrbValue : IComponentData
{
    public float Value;
}

// 金币实体携带的金币数量。和 ExperienceOrbValue 一样，在敌人死亡生成掉落时写入。
public struct GoldOrbValue : IComponentData
{
    public int Value;
}

// 敌人死亡时生成经验球所需的数据
public struct EnemyExperienceDropData : IComponentData
{
    public Entity ExpBallPrefab;
    public float ExpValue;
    public Entity GoldCoinPrefab;
    public int GoldValue;
}

// 防止同一个敌人重复生成经验球
public struct ExperienceDropSpawned : IComponentData, IEnableableComponent
{
}
#endregion
#region Baker阶段
public class ExperienceAndGoldAuthoring : MonoBehaviour
{
   [Header("经验掉落预制体")]
   public GameObject ExpBallPrefab;
   [Header("经验值")]
   public float ExpValue;
   [Header("金币掉落预制体")]
   public GameObject GoldCoinPrefab;
   [Header("金币数量")]
   public int GoldValue;
  private class Baker : Baker<ExperienceAndGoldAuthoring>
  {
    public override void Bake(ExperienceAndGoldAuthoring authoring)
    {
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      var expBallPrefab = authoring.ExpBallPrefab == null
        ? Entity.Null
        : GetEntity(authoring.ExpBallPrefab, TransformUsageFlags.Dynamic);
      var goldCoinPrefab = authoring.GoldCoinPrefab == null
        ? Entity.Null
        : GetEntity(authoring.GoldCoinPrefab, TransformUsageFlags.Dynamic);

      if (authoring.GoldValue > 0 && authoring.GoldCoinPrefab == null)
      {
        Debug.LogWarning("敌人配置了金币数量，但没有配置 GoldCoinPrefab，金币不会生成。", authoring);
      }

         //添加经验生成组件
      AddComponent(entity, new EnemyExperienceDropData
      {
        ExpBallPrefab = expBallPrefab,
        ExpValue = authoring.ExpValue,
        GoldCoinPrefab = goldCoinPrefab,
        GoldValue = math.max(0, authoring.GoldValue),
      });
      AddComponent<ExperienceDropSpawned>(entity);
      SetComponentEnabled<ExperienceDropSpawned>(entity, false);
    }
  }
}
#endregion
#region System阶段
// 敌人死亡后生成经验球
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ProcessDamageThisFrameSystem))]
[UpdateBefore(typeof(CharacterDeathSystem))]
public partial struct ExperienceDropSpawnSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            return;
        }

        var ecbSystem = SystemAPI.GetSingleton<BeginSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        var spawnedLookup = SystemAPI.GetComponentLookup<ExperienceDropSpawned>();

        //当敌人死亡且拥有 EnemyExperienceDropData 时，同时生成经验球和金币。
        //两种掉落共享同一个 ExperienceDropSpawned 标记，保证同一个敌人只处理一次。
        foreach (var (dead, dropData, transform, entity) in
                 SystemAPI.Query<EnabledRefRO<CharacterDead>, EnemyExperienceDropData,
                     LocalTransform>().WithEntityAccess())
        {
            if (!dead.ValueRO || spawnedLookup.IsComponentEnabled(entity))
            {
                continue;
            }

            if (dropData.ExpBallPrefab != Entity.Null &&
                state.EntityManager.Exists(dropData.ExpBallPrefab))
            {
                var experienceOrb = ecb.Instantiate(dropData.ExpBallPrefab);
                //获取预制体的Transform数据，保留预制体自身旋转和缩放。
                var orbTransform = state.EntityManager.GetComponentData<LocalTransform>(dropData.ExpBallPrefab);
                orbTransform.Position = transform.Position;
                orbTransform.Position.y -= 0.45f;
                ecb.SetComponent(experienceOrb, orbTransform);
                //经验球预制体通常只保存外观，运行时实例补充本次掉落的经验值。
                ecb.AddComponent(experienceOrb, new ExperienceOrbValue
                {
                    Value = dropData.ExpValue,
                });
                ecb.AddComponent<DestroyEntityFlag>(experienceOrb);
                ecb.SetComponentEnabled<DestroyEntityFlag>(experienceOrb, false);
            }

            if (dropData.GoldCoinPrefab != Entity.Null &&
                dropData.GoldValue > 0 &&
                state.EntityManager.Exists(dropData.GoldCoinPrefab))
            {
                var goldCoin = ecb.Instantiate(dropData.GoldCoinPrefab);
                //金币与经验球错开一点，避免两个掉落物完全重叠。
                var goldTransform = state.EntityManager.GetComponentData<LocalTransform>(dropData.GoldCoinPrefab);
                goldTransform.Position = transform.Position + new Unity.Mathematics.float3(0.35f, -0.45f, 0f);
                ecb.SetComponent(goldCoin, goldTransform);
                // 金币预制体只负责外观；和经验球一致，运行时写入本次掉落的金币数量。
                ecb.AddComponent(goldCoin, new GoldOrbValue
                {
                    Value = dropData.GoldValue,
                });
                ecb.AddComponent<DestroyEntityFlag>(goldCoin);
                ecb.SetComponentEnabled<DestroyEntityFlag>(goldCoin, false);
            }

            spawnedLookup.SetComponentEnabled(entity, true);
        }
    }
}
#endregion
