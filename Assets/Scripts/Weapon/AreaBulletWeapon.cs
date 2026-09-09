using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;

#region 组件
// 玩家身上的领域武器运行时数据。
public struct AreaBulletWeapon : IComponentData
{
    public FixedString64Bytes WeaponId;
    public Entity AreaPrefab;
    public int AttackDamage;
    public float AttackCooldown;
    public float AttackRange;
    public CollisionFilter CollisionFilter;
}

// 保存玩家当前生成的领域实体，保证同一把武器只生成一个领域。
public struct AreaBulletWeaponReference : IComponentData
{
    public Entity AreaEntity;
}

// 保存下一次领域攻击允许执行的时间。
public struct AreaBulletWeaponCooldown : IComponentData
{
    public double NextAttackTime;
}
#endregion

#region System阶段
// 生成领域实体、同步领域位置和缩放，并按冷却时间攻击范围内的敌人。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct AreaBulletWeaponSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 场景重开期间禁止旧玩家再实例化领域预制体或写入战斗状态。
        if (PlayerSpawnSystem.RuntimeCleanupRequested)
        {
            return;
        }

        var elapsedTime = SystemAPI.Time.ElapsedTime;
        var playerPhysics = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);

        foreach (var (weapon, cooldown, reference, playerTransform, playerEntity) in
            SystemAPI.Query<AreaBulletWeapon, RefRW<AreaBulletWeaponCooldown>,
                RefRW<AreaBulletWeaponReference>, LocalTransform>()
                .WithAll<PlayerTag>()
                .WithNone<CharacterDead>()
                .WithEntityAccess())
        {
            if (weapon.AreaPrefab == Entity.Null ||
                !state.EntityManager.Exists(weapon.AreaPrefab))
            {
                continue;
            }

            var areaEntity = reference.ValueRO.AreaEntity;
            var areaTransform = LocalTransform.FromPositionRotationScale(
                playerTransform.Position + new float3(0f, -0.5f, 0f),
                quaternion.identity,
                math.max(0f, weapon.AttackRange));

            if (areaEntity == Entity.Null ||
                !state.EntityManager.Exists(areaEntity))
            {
                areaEntity = ecb.Instantiate(weapon.AreaPrefab);
                ecb.SetComponent(areaEntity, areaTransform);
                ecb.SetComponent(playerEntity, new AreaBulletWeaponReference
                {
                    AreaEntity = areaEntity,
                });
            }
            else if (state.EntityManager.HasComponent<LocalTransform>(areaEntity))
            {
                ecb.SetComponent(areaEntity, areaTransform);
            }

            if (cooldown.ValueRO.NextAttackTime > elapsedTime)
            {
                continue;
            }

            // AreaBullet 预制体的 SphereCollider 半径为 0.5，缩放等于攻击范围时实际半径为范围的一半。
            // 领域会直接写入敌人的伤害缓冲区，先等待其他攻击 Job 完成。
            state.EntityManager.CompleteAllTrackedJobs();

            var overlapHits = new NativeList<DistanceHit>(state.WorldUpdateAllocator);
            if (playerPhysics.OverlapSphere(
                    playerTransform.Position,
                    math.max(0f, weapon.AttackRange * 0.5f),
                    ref overlapHits,
                    weapon.CollisionFilter))
            {
                var damagedEnemies = new NativeHashSet<Entity>(
                    overlapHits.Length,
                    state.WorldUpdateAllocator);

                foreach (var overlapHit in overlapHits)
                {
                    var enemyEntity = overlapHit.Entity;
                    if (!state.EntityManager.Exists(enemyEntity) ||
                        !damagedEnemies.Add(enemyEntity))
                    {
                        continue;
                    }

                    if (state.EntityManager.HasComponent<NetworkEnemyTag>(enemyEntity) &&
                        state.EntityManager.HasComponent<NetworkEnemyIdentity>(enemyEntity) &&
                        state.EntityManager.HasBuffer<NetworkEnemyHitIntent>(playerEntity))
                    {
                        // 联机时提交 EnemyId 和当前稳定 WeaponId；不能由客户端在网络敌人上写本地生命或伤害。
                        state.EntityManager.GetBuffer<NetworkEnemyHitIntent>(playerEntity)
                            .Add(new NetworkEnemyHitIntent
                            {
                                EnemyId = state.EntityManager
                                    .GetComponentData<NetworkEnemyIdentity>(enemyEntity).EnemyId,
                                WeaponId = weapon.WeaponId,
                            });
                    }
                    else if (state.EntityManager.HasComponent<EnemyTag>(enemyEntity) &&
                             state.EntityManager.HasBuffer<DamageThisFrame>(enemyEntity))
                    {
                        // 单机敌人维持原本本地伤害逻辑。
                        state.EntityManager.GetBuffer<DamageThisFrame>(enemyEntity).Add(
                            new DamageThisFrame { Value = weapon.AttackDamage });
                    }
                }
            }

            cooldown.ValueRW.NextAttackTime = elapsedTime +
                math.max(0.01f, weapon.AttackCooldown);
        }

        ecb.Playback(state.EntityManager);
    }
}
#endregion
