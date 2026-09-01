using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;

#region 组件
// 远程敌人子弹的运行时数据，由发射它的远程敌人写入。
public struct YuanChengEnemyBulletData : IComponentData
{
    public float MoveSpeed;
    public float AttackDamage;
}

// 子弹生命周期，防止未命中目标的子弹永久留在场上。
public struct YuanChengEnemyBulletLifetime : IComponentData
{
    public float RemainingTime;
}
#endregion

#region Baker阶段
public class YuanChengEnemyBulletAuthoring : MonoBehaviour
{
    private class Baker : Baker<YuanChengEnemyBulletAuthoring>
    {
        public override void Bake(YuanChengEnemyBulletAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new YuanChengEnemyBulletData());
            AddComponent(entity, new YuanChengEnemyBulletLifetime
            {
                RemainingTime = 8f,
            });
            AddComponent<DestroyEntityFlag>(entity);
            SetComponentEnabled<DestroyEntityFlag>(entity, false);
        }
    }
}
#endregion

#region System阶段
// 远程敌人子弹沿生成时的朝向直线飞行。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
[BurstCompile]
public partial struct YuanChengEnemyBulletMoveSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        // 物理阶段的 BulletAttackJob 会写入 DestroyEntityFlag，读取前必须完成已跟踪 Job。
        state.EntityManager.CompleteAllTrackedJobs();
        var destroyLookup = SystemAPI.GetComponentLookup<DestroyEntityFlag>();

        // DestroyEntityFlag 是可启用组件，直接把 EnabledRefRW 放进查询会过滤掉初始禁用的子弹。
        // 这里查询所有子弹，再通过 Lookup 跳过已经标记销毁的实体。
        state.Dependency = new YuanChengEnemyBulletMoveJob
        {
            DeltaTime = deltaTime,
            DestroyLookup = destroyLookup,
        }.ScheduleParallel(state.Dependency);
    }
}
#endregion

#region Job阶段
[BurstCompile]
public partial struct YuanChengEnemyBulletMoveJob : IJobEntity
{
    public float DeltaTime;
    // 每个子弹只写自己的销毁标记；Unity 无法从 Entity 参数推断这一点，
    // 因此显式关闭并行安全检查的跨实体限制，避免错误地禁止并行调度。
    [NativeDisableParallelForRestriction]
    public ComponentLookup<DestroyEntityFlag> DestroyLookup;

    public void Execute(
        Entity entity,
        ref LocalTransform transform,
        in YuanChengEnemyBulletData bulletData,
        ref YuanChengEnemyBulletLifetime lifetime)
    {
        if (DestroyLookup.IsComponentEnabled(entity))
        {
            return;
        }

        transform.Position += transform.Forward() * bulletData.MoveSpeed * DeltaTime;
        lifetime.RemainingTime -= DeltaTime;
        if (lifetime.RemainingTime <= 0f)
        {
            DestroyLookup.SetComponentEnabled(entity, true);
        }
    }
}
#endregion

// 子弹命中玩家后写入玩家伤害缓冲，并销毁自身。
#region System阶段
[UpdateInGroup(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(PhysicsSimulationGroup))]
[UpdateBefore(typeof(AfterPhysicsSystemGroup))]
[BurstCompile]
public partial struct YuanChengEnemyBulletAttackSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<SimulationSingleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var attackJob = new YuanChengEnemyBulletAttackJob
        {
            BulletLookup = SystemAPI.GetComponentLookup<YuanChengEnemyBulletData>(true),
            PlayerLookup = SystemAPI.GetComponentLookup<PlayerTag>(true),
            DamageLookup = SystemAPI.GetBufferLookup<DamageThisFrame>(),
            DestroyLookup = SystemAPI.GetComponentLookup<DestroyEntityFlag>(),
            DeadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true),
            InvulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>(true),
        };

        var simulationSingleton = SystemAPI.GetSingleton<SimulationSingleton>();
        state.Dependency = attackJob.Schedule(simulationSingleton, state.Dependency);
    }
}
#endregion

#region Job阶段

[BurstCompile]
public struct YuanChengEnemyBulletAttackJob : ITriggerEventsJob
{
    [ReadOnly] public ComponentLookup<YuanChengEnemyBulletData> BulletLookup;
    [ReadOnly] public ComponentLookup<PlayerTag> PlayerLookup;
    public BufferLookup<DamageThisFrame> DamageLookup;
    public ComponentLookup<DestroyEntityFlag> DestroyLookup;
    [ReadOnly] public ComponentLookup<CharacterDead> DeadLookup;
    [ReadOnly] public ComponentLookup<PlayerInvulnerabilityState> InvulnerabilityLookup;

    public void Execute(TriggerEvent triggerEvent)
    {
        Entity bulletEntity;
        Entity playerEntity;
        if (BulletLookup.HasComponent(triggerEvent.EntityA) &&
            PlayerLookup.HasComponent(triggerEvent.EntityB))
        {
            bulletEntity = triggerEvent.EntityA;
            playerEntity = triggerEvent.EntityB;
        }
        else if (BulletLookup.HasComponent(triggerEvent.EntityB) &&
                 PlayerLookup.HasComponent(triggerEvent.EntityA))
        {
            bulletEntity = triggerEvent.EntityB;
            playerEntity = triggerEvent.EntityA;
        }
        else
        {
            return;
        }

        if (!DestroyLookup.HasComponent(bulletEntity) ||
            !DamageLookup.HasBuffer(playerEntity))
        {
            return;
        }

        DestroyLookup.SetComponentEnabled(bulletEntity, true);

        if (DeadLookup.HasComponent(playerEntity) && DeadLookup.IsComponentEnabled(playerEntity))
        {
            return;
        }

        if (InvulnerabilityLookup.HasComponent(playerEntity) &&
            InvulnerabilityLookup[playerEntity].RemainingTime > 0f)
        {
            return;
        }

        DamageLookup[playerEntity].Add(new DamageThisFrame
        {
            Value = BulletLookup[bulletEntity].AttackDamage,
        });
    }
}
#endregion
