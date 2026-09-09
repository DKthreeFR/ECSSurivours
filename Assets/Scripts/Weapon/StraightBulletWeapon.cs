using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;


#region 组件
// 玩家默认直线子弹武器的数据组件。
public struct StraightBulletWeapon : IComponentData
{
    /// <summary>服务端确认的稳定武器 ID，用于把本地开火事件交给网络层。</summary>
    public FixedString64Bytes WeaponId;
    public Entity BulletPrefab;
    public float CoolDownTime;
    public float3 DetectionSize;
    public float BulletMoveSpeed;
    public int BulletAttackDamage;
    public CollisionFilter CollisionFilter;
}

// 直线子弹武器下一次可以攻击的时间戳。
public struct StraightBulletWeaponCooldown : IComponentData
{
    public float Value;
}
#endregion

#region System阶段
// 直线子弹武器：索敌并生成一枚朝最近敌人飞行的子弹。
//玩家身上有这个武器组件才会启用这个系统相关的逻辑
public partial struct StraightBulletWeaponSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 重开/离开场景时不能再让旧玩家引用即将被卸载的 SubScene 子弹预制体。
        if (PlayerSpawnSystem.RuntimeCleanupRequested)
        {
            return;
        }

        var elapsedTime = SystemAPI.Time.ElapsedTime;
        // 子弹生成不需要延迟到下一帧初始化阶段。当前帧 Playback 可以避免场景切换
        // 以后，旧 ECB 仍携带已经由 SubScene 卸载的 BulletPrefab Entity。
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        var physicsWorldSingleton = SystemAPI.GetSingleton<PhysicsWorldSingleton>();

        foreach (var (cooldown, weapon, transform, playerEntity) in
            SystemAPI.Query<RefRW<StraightBulletWeaponCooldown>, StraightBulletWeapon, LocalTransform>()
                .WithAll<PlayerTag>()
                .WithNone<CharacterDead>()
                .WithEntityAccess())
        {
            if (weapon.BulletPrefab == Entity.Null ||
                !state.EntityManager.Exists(weapon.BulletPrefab) ||
                !state.EntityManager.HasComponent<LocalTransform>(weapon.BulletPrefab))
            {
                // SubScene 仍在加载，或正在卸载时，等待下一帧重新读取有效预制体。
                continue;
            }

            if (cooldown.ValueRO.Value > elapsedTime)
            {
                continue;
            }

            var spawnPosition = transform.Position;
            var aabbInput = new OverlapAabbInput
            {
                Aabb = new Aabb
                {
                  Min = spawnPosition - weapon.DetectionSize,
                    Max = spawnPosition + weapon.DetectionSize,
                },
                Filter = weapon.CollisionFilter,
            };

            var overlapHits = new NativeList<int>(state.WorldUpdateAllocator);
            if (!physicsWorldSingleton.OverlapAabb(aabbInput, ref overlapHits))
            {
                continue;
            }

            var maxDistanceSq = float.MaxValue;
            var closestEnemyPosition = float3.zero;
            foreach (var overlapHit in overlapHits)
            {
                var enemyPosition = physicsWorldSingleton.Bodies[overlapHit].WorldFromBody.pos;
                var distanceToEnemySq = math.distancesq(enemyPosition, spawnPosition);
                if (distanceToEnemySq < maxDistanceSq)
                {
                    maxDistanceSq = distanceToEnemySq;
                    closestEnemyPosition = enemyPosition;
                }
            }

            var vectorToEnemy = closestEnemyPosition - spawnPosition;
            var bulletDirection = math.normalizesafe(
                new float3(vectorToEnemy.x, 0f, vectorToEnemy.z));
            var spawnOrientation = quaternion.LookRotationSafe(bulletDirection, math.up());

            var newBullet = ecb.Instantiate(weapon.BulletPrefab);
            var bulletTransform = SystemAPI.GetComponent<LocalTransform>(weapon.BulletPrefab);
            bulletTransform.Position = spawnPosition;
            bulletTransform.Rotation = spawnOrientation;
            ecb.SetComponent(newBullet, bulletTransform);
            //给子弹传递值
            ecb.SetComponent(newBullet, new StraightBulletData
            {
                WeaponId = weapon.WeaponId,
                MoveSpeed = weapon.BulletMoveSpeed,
                AttackDamage = weapon.BulletAttackDamage,
                Owner = playerEntity,
            });

#if FANTASY_UNITY
            // 子弹已经确定了真实发射方向。只记录意图，Session 发送由独立网络适配器完成。
            if (state.EntityManager.HasBuffer<NetworkWeaponFireIntent>(playerEntity))
            {
                state.EntityManager.GetBuffer<NetworkWeaponFireIntent>(playerEntity).Add(
                    new NetworkWeaponFireIntent
                    {
                        WeaponId = weapon.WeaponId,
                        Direction = new float2(bulletDirection.x, bulletDirection.z),
                    });
            }
#endif

            cooldown.ValueRW.Value = (float)(elapsedTime + weapon.CoolDownTime);
        }

        ecb.Playback(state.EntityManager);
    }
}
#endregion
