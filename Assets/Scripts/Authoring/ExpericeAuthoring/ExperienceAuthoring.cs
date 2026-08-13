using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
//改脚本挂载到怪物身上 确保怪物死亡后生成经验球
#region 组件
// 经验球携带的经验值 创建时给球加上该组件并赋值
public struct ExperienceOrbValue : IComponentData
{
    public float Value;
}

// 敌人死亡时生成经验球所需的数据
public struct EnemyExperienceDropData : IComponentData
{
    public Entity ExpBallPrefab;
    public float ExpValue;
}

// 防止同一个敌人重复生成经验球
public struct ExperienceDropSpawned : IComponentData, IEnableableComponent
{
}
#endregion
#region Baker阶段
public class ExperienceAuthoring : MonoBehaviour
{
   public GameObject ExpBallPrefab;
  public float ExpValue;
  private class Baker : Baker<ExperienceAuthoring>
  {
    public override void Bake(ExperienceAuthoring authoring)
    {
      var entity = GetEntity(TransformUsageFlags.Dynamic);
         //添加经验生成组件
      AddComponent(entity, new EnemyExperienceDropData
      {
        ExpBallPrefab = GetEntity(authoring.ExpBallPrefab, TransformUsageFlags.Dynamic),
        ExpValue = authoring.ExpValue,
      });
      AddComponent<ExperienceDropSpawned>(entity);
      SetComponentEnabled<ExperienceDropSpawned>(entity, false);
    }
  }
}
#endregion
#region 系统
// 敌人死亡后生成经验球
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ProcessDamageThisFrameSystem))]
[UpdateBefore(typeof(CharacterDeathSystem))]
public partial struct ExperienceDropSpawnSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var ecbSystem = SystemAPI.GetSingleton<BeginSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        var spawnedLookup = SystemAPI.GetComponentLookup<ExperienceDropSpawned>();

        //当角色死亡 切该角色有敌人死亡经验组件时 生成经验球 经验球预制体
        //EnemyExperienceDropData 组件只在怪物身上有 所以只有怪物死亡会产生经验球
        foreach (var (dead, dropData, transform, entity) in
                 SystemAPI.Query<EnabledRefRO<CharacterDead>, EnemyExperienceDropData,
                     LocalTransform>().WithEntityAccess())
        {
            if (!dead.ValueRO || spawnedLookup.IsComponentEnabled(entity))
            {
                continue;
            }

            var experienceOrb = ecb.Instantiate(dropData.ExpBallPrefab);
            //获取预制体的Transform数据 保证和预制体大小一致
            var orbTransform = state.EntityManager.GetComponentData<LocalTransform>(dropData.ExpBallPrefab);
            //生成在怪物死亡的地方
            orbTransform.Position = transform.Position;
            orbTransform.Position.y -= 0.45f;
            ecb.SetComponent(experienceOrb, orbTransform);
            //给经验球加上该组件并赋值
            ecb.AddComponent(experienceOrb, new ExperienceOrbValue
            {
                Value = dropData.ExpValue,
            });
            ecb.AddComponent<DestroyEntityFlag>(experienceOrb);
            ecb.SetComponentEnabled<DestroyEntityFlag>(experienceOrb, false);

            spawnedLookup.SetComponentEnabled(entity, true);
        }
    }
}
#endregion
