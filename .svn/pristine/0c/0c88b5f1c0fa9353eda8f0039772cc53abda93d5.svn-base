using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;


#region 组件
// 玩家默认直线子弹武器的数据组件。
public struct StraightBulletWeapon : IComponentData
{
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
        var elapsedTime = SystemAPI.Time.ElapsedTime;
        var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);
        var physicsWorldSingleton = SystemAPI.GetSingleton<PhysicsWorldSingleton>();

        foreach (var (cooldown, weapon, transform) in
            SystemAPI.Query<RefRW<StraightBulletWeaponCooldown>, StraightBulletWeapon, LocalTransform>()
                .WithAll<PlayerTag>()
                .WithNone<CharacterDead>())
        {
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
                MoveSpeed = weapon.BulletMoveSpeed,
                AttackDamage = weapon.BulletAttackDamage,
            });

            cooldown.ValueRW.Value = (float)(elapsedTime + weapon.CoolDownTime);
        }
    }
}
#endregion
