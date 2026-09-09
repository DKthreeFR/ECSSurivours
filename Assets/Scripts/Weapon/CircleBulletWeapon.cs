using Unity.Collections;
using Unity.Entities;
using Unity.Burst;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

#region 组件
// 环绕武器的运行时配置。
public struct CircleBulletWeapon : IComponentData
{
    public FixedString64Bytes WeaponId;
    public Entity BulletPrefab;
    public int AttackDamage;
    public float RotationSpeed;
    public float OrbitDistance;
    public int OrbitCount;
}

// 记录当前玩家生成的环绕物，方便调整环绕数量。
public struct CircleBulletWeaponOrbitReference : IBufferElementData
{
    public Entity OrbitEntity;
}

// 单个环绕物的运行时状态。
public struct CircleBulletOrbit : IComponentData
{
    public Entity Owner;
    public int SlotIndex;
    public float Angle;
}
#endregion

#region System阶段
// 根据武器当前的环绕数量，生成或删除环绕物。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct CircleBulletWeaponSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 场景重开期间禁止旧玩家再实例化或调整环绕物，避免 ECB 跨 SubScene 卸载。
        if (PlayerSpawnSystem.RuntimeCleanupRequested)
        {
            return;
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);

        foreach (var (weapon, references, playerEntity) in
            SystemAPI.Query<CircleBulletWeapon, DynamicBuffer<CircleBulletWeaponOrbitReference>>()
                .WithAll<PlayerTag>()
                .WithNone<CharacterDead>()
                .WithEntityAccess())
        {
            if (weapon.BulletPrefab == Entity.Null ||
                !state.EntityManager.Exists(weapon.BulletPrefab))
            {
                continue;
            }

            var desiredCount = math.max(0, weapon.OrbitCount);
            var shouldRedistribute = references.Length != desiredCount;

            // 先从后往前删除无效或多余的环绕物，避免影响前面的索引。
            for (var index = references.Length - 1; index >= 0; index--)
            {
                var orbitEntity = references[index].OrbitEntity;
                var shouldRemove = index >= desiredCount ||
                    orbitEntity == Entity.Null ||
                    !state.EntityManager.Exists(orbitEntity);

                if (!shouldRemove)
                {
                    continue;
                }

                if (orbitEntity != Entity.Null && state.EntityManager.Exists(orbitEntity))
                {
                    ecb.DestroyEntity(orbitEntity);
                }

                references.RemoveAt(index);
                shouldRedistribute = true;
            }

            var currentCount = references.Length;
            for (var slotIndex = currentCount; slotIndex < desiredCount; slotIndex++)
            {
                var orbitEntity = ecb.Instantiate(weapon.BulletPrefab);
                var angle = desiredCount == 0
                    ? 0f
                    : math.TAU * slotIndex / desiredCount;

                ecb.SetComponent(orbitEntity, new CircleBulletOrbit
                {
                    Owner = playerEntity,
                    SlotIndex = slotIndex,
                    Angle = angle,
                });
                ecb.SetComponent(orbitEntity, new CircleBulletData
                {
                    AttackDamage = weapon.AttackDamage,
                });
                ecb.AppendToBuffer(playerEntity, new CircleBulletWeaponOrbitReference
                {
                    OrbitEntity = orbitEntity,
                });
            }

            // 环绕数量变化后，重新均匀分配已有环绕物的位置。
            if (shouldRedistribute)
            {
                var spacingCount = math.max(1, desiredCount);
                for (var index = 0; index < references.Length; index++)
                {
                    var orbitEntity = references[index].OrbitEntity;
                    if (!state.EntityManager.Exists(orbitEntity) ||
                        !state.EntityManager.HasComponent<CircleBulletOrbit>(orbitEntity))
                    {
                        continue;
                    }

                    var orbit = state.EntityManager.GetComponentData<CircleBulletOrbit>(orbitEntity);
                    orbit.SlotIndex = index;
                    orbit.Angle = math.TAU * index / spacingCount;
                    ecb.SetComponent(orbitEntity, orbit);
                }
            }
        }

        ecb.Playback(state.EntityManager);
    }
}
#endregion

#region System阶段
// 每帧更新环绕物的位置，让它们围绕玩家旋转。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(CircleBulletWeaponSystem))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
[BurstCompile]
public partial struct CircleBulletOrbitSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        var weaponLookup = SystemAPI.GetComponentLookup<CircleBulletWeapon>(true);
        var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true);
        // Orbit Job 会写入环绕物的 LocalTransform，因此不能再通过 ComponentLookup
        // 读取同类型的 LocalTransform，否则 Entities 会判定两个容器可能发生别名。
        // LocalToWorld 提供拥有者的世界坐标，既避免别名，也满足环绕物跟随需求。
        var ownerTransformLookup = SystemAPI.GetComponentLookup<LocalToWorld>(true);

        state.Dependency = new CircleBulletOrbitJob
        {
            DeltaTime = deltaTime,
            WeaponLookup = weaponLookup,
            OwnerTransformLookup = ownerTransformLookup,
            DeadLookup = deadLookup,
        }.ScheduleParallel(state.Dependency);
    }
}
#endregion

#region Job阶段
[BurstCompile]
public partial struct CircleBulletOrbitJob : IJobEntity
{
    public float DeltaTime;
    [ReadOnly] public ComponentLookup<CircleBulletWeapon> WeaponLookup;
    [ReadOnly] public ComponentLookup<LocalToWorld> OwnerTransformLookup;
    [ReadOnly] public ComponentLookup<CharacterDead> DeadLookup;

    public void Execute(
        ref CircleBulletOrbit orbit,
        ref LocalTransform transform,
        ref CircleBulletData bulletData)
    {
        var owner = orbit.Owner;
        if (owner == Entity.Null ||
            !WeaponLookup.HasComponent(owner) ||
            !OwnerTransformLookup.HasComponent(owner) ||
            (DeadLookup.HasComponent(owner) && DeadLookup.IsComponentEnabled(owner)))
        {
            return;
        }

        var weapon = WeaponLookup[owner];
        orbit.Angle += math.radians(weapon.RotationSpeed) * DeltaTime;
        orbit.Angle = math.fmod(orbit.Angle, math.TAU);
        if (orbit.Angle < 0f)
        {
            orbit.Angle += math.TAU;
        }

        var ownerPosition = OwnerTransformLookup[owner].Position;
        var distance = math.max(0f, weapon.OrbitDistance);
        var offset = new float3(
            math.cos(orbit.Angle) * distance,
            0f,
            math.sin(orbit.Angle) * distance);

        transform.Position = ownerPosition + offset;
        transform.Rotation = quaternion.RotateY(-orbit.Angle);
        bulletData.AttackDamage = weapon.AttackDamage;
    }
}
#endregion

// 处理环绕物与敌人的触发伤害，每个环绕物对每个敌人单独计算冷却。
#region System阶段
[UpdateInGroup(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(PhysicsSimulationGroup))]
[UpdateBefore(typeof(AfterPhysicsSystemGroup))]
[BurstCompile]
public partial struct CircleBulletAttackSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true);

        // 先减少所有环绕物的目标冷却，冷却结束后移除记录。
        foreach (var cooldownBuffer in SystemAPI.Query<DynamicBuffer<CircleBulletTargetCooldown>>())
        {
            var cooldowns = cooldownBuffer;
            for (var index = cooldowns.Length - 1; index >= 0; index--)
            {
                var cooldown = cooldowns[index];
                cooldown.RemainingTime -= deltaTime;
                if (cooldown.RemainingTime <= 0f)
                {
                    cooldowns.RemoveAt(index);
                    continue;
                }

                cooldowns[index] = cooldown;
            }
        }

        var attackJob = new CircleBulletAttackJob
        {
            CircleBulletDataLookup = SystemAPI.GetComponentLookup<CircleBulletData>(true),
            EnemyTagLookup = SystemAPI.GetComponentLookup<EnemyTag>(true),
            NetworkEnemyTagLookup = SystemAPI.GetComponentLookup<NetworkEnemyTag>(true),
            NetworkEnemyIdentityLookup = SystemAPI.GetComponentLookup<NetworkEnemyIdentity>(true),
            OrbitLookup = SystemAPI.GetComponentLookup<CircleBulletOrbit>(true),
            WeaponLookup = SystemAPI.GetComponentLookup<CircleBulletWeapon>(true),
            DeadLookup = deadLookup,
            DamageBufferLookup = SystemAPI.GetBufferLookup<DamageThisFrame>(),
            HitIntentLookup = SystemAPI.GetBufferLookup<NetworkEnemyHitIntent>(),
            CooldownBufferLookup = SystemAPI.GetBufferLookup<CircleBulletTargetCooldown>(),
        };

        var simulationSingleton = SystemAPI.GetSingleton<SimulationSingleton>();
        state.Dependency = attackJob.Schedule(simulationSingleton, state.Dependency);
    }
}
#endregion

#region Job阶段
public partial struct CircleBulletAttackJob : ITriggerEventsJob
{
    [ReadOnly] public ComponentLookup<CircleBulletData> CircleBulletDataLookup;
    [ReadOnly] public ComponentLookup<EnemyTag> EnemyTagLookup;
    [ReadOnly] public ComponentLookup<NetworkEnemyTag> NetworkEnemyTagLookup;
    [ReadOnly] public ComponentLookup<NetworkEnemyIdentity> NetworkEnemyIdentityLookup;
    [ReadOnly] public ComponentLookup<CircleBulletOrbit> OrbitLookup;
    [ReadOnly] public ComponentLookup<CircleBulletWeapon> WeaponLookup;
    [ReadOnly] public ComponentLookup<CharacterDead> DeadLookup;
    public BufferLookup<DamageThisFrame> DamageBufferLookup;
    public BufferLookup<NetworkEnemyHitIntent> HitIntentLookup;
    public BufferLookup<CircleBulletTargetCooldown> CooldownBufferLookup;

    public void Execute(TriggerEvent triggerEvent)
    {
        Entity circleBulletEntity;
        Entity enemyEntity;

        if (CircleBulletDataLookup.HasComponent(triggerEvent.EntityA) &&
            (EnemyTagLookup.HasComponent(triggerEvent.EntityB) || NetworkEnemyTagLookup.HasComponent(triggerEvent.EntityB)))
        {
            circleBulletEntity = triggerEvent.EntityA;
            enemyEntity = triggerEvent.EntityB;
        }
        else if (CircleBulletDataLookup.HasComponent(triggerEvent.EntityB) &&
                 (EnemyTagLookup.HasComponent(triggerEvent.EntityA) || NetworkEnemyTagLookup.HasComponent(triggerEvent.EntityA)))
        {
            circleBulletEntity = triggerEvent.EntityB;
            enemyEntity = triggerEvent.EntityA;
        }
        else
        {
            return;
        }

        if (!CooldownBufferLookup.HasBuffer(circleBulletEntity))
        {
            return;
        }

        // 环绕物实体在玩家死亡时可能还存在一小段时间。
        // 必须从拥有者读取 CharacterDead，避免死亡后继续造成单机伤害或发送联机命中意图。
        if (!OrbitLookup.HasComponent(circleBulletEntity))
        {
            return;
        }

        var owner = OrbitLookup[circleBulletEntity].Owner;
        if (owner == Entity.Null ||
            (DeadLookup.HasComponent(owner) && DeadLookup.IsComponentEnabled(owner)))
        {
            return;
        }

        var cooldowns = CooldownBufferLookup[circleBulletEntity];
        for (var index = 0; index < cooldowns.Length; index++)
        {
            if (cooldowns[index].Target == enemyEntity)
            {
                return;
            }
        }

        var isNetworkEnemy = NetworkEnemyTagLookup.HasComponent(enemyEntity) &&
                             NetworkEnemyIdentityLookup.HasComponent(enemyEntity);
        if (isNetworkEnemy)
        {
            if (!HitIntentLookup.HasBuffer(owner))
            {
                return;
            }

            HitIntentLookup[owner].Add(new NetworkEnemyHitIntent
            {
                EnemyId = NetworkEnemyIdentityLookup[enemyEntity].EnemyId,
                WeaponId = WeaponLookup.HasComponent(owner)
                    ? WeaponLookup[owner].WeaponId
                    : default,
            });
        }
        else
        {
            if (!DamageBufferLookup.HasBuffer(enemyEntity))
            {
                return;
            }

            // 单机敌人继续走本地 DamageThisFrame 伤害链路。
            DamageBufferLookup[enemyEntity].Add(new DamageThisFrame
            {
                Value = CircleBulletDataLookup[circleBulletEntity].AttackDamage,
            });
        }

        cooldowns.Add(new CircleBulletTargetCooldown
        {
            Target = enemyEntity,
            RemainingTime = 0.5f,
        });
    }
}
#endregion
