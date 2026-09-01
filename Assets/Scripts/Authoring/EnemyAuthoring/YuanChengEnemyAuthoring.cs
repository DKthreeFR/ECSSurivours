using Unity.Entities;
using Unity.Burst;
using Unity.Mathematics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;

#region 组件
// 远程敌人的运行时配置。攻击范围 a 和停止距离 b 都由预制体独立配置。
public struct RangedEnemyData : IComponentData
{
    public Entity BulletPrefab;
    public float AttackDamage;
    public float AttackCooldown;
    public float AttackRange;
    public float StoppingDistance;
    public float BulletSpeed;
    public float BulletLifetime;
    public float BulletSpawnDistance;
}

// 远程敌人下一次可攻击的时间戳。
public struct RangedEnemyCooldown : IComponentData
{
    public double NextAttackTime;
}
#endregion

#region Baker阶段
// 远程敌人：进入攻击范围后发射子弹，并在停止距离处保持与玩家的距离。
[RequireComponent(typeof(CharacterAuthoring))]
public class YuanChengEnemyAuthoring : MonoBehaviour
{
    [Header("远程攻击子弹")]
    public GameObject BulletPrefab;

    [Header("攻击伤害")]
    public float AttackDamage = 10f;

    [Header("攻击冷却时间")]
    public float AttackCooldown = 1.5f;

    [Header("攻击触发范围 a")]
    public float AttackRange = 10f;

    [Header("停止靠近距离 b")]
    public float StoppingDistance = 6f;

    [Header("子弹移动速度")]
    public float BulletSpeed = 8f;

    [Header("子弹最大存在时间")]
    public float BulletLifetime = 8f;

    [Header("子弹生成位置距离")]
    public float BulletSpawnDistance = 0.8f;

    private class Baker : Baker<YuanChengEnemyAuthoring>
    {
        public override void Bake(YuanChengEnemyAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            var attackRange = math.max(0.1f, authoring.AttackRange);
            var stoppingDistance = math.clamp(authoring.StoppingDistance, 0f, attackRange);
            var bulletPrefab = authoring.BulletPrefab == null
                ? Entity.Null
                : GetEntity(authoring.BulletPrefab, TransformUsageFlags.Dynamic);

            if (authoring.BulletPrefab == null)
            {
                Debug.LogError("远程敌人缺少 YuanChengEnemyBullet 预制体引用，无法发射子弹。", authoring);
            }

            AddComponent<EnemyTag>(entity);
            // 单机远程敌人的接近与退让由 A* 路径系统处理；
            // RangedEnemyData 仍会被 A* 用来计算 StoppingDistance 目标格。
            AddComponent<SinglePlayerAStarMeleeTag>(entity);
            AddComponent(entity, new RangedEnemyData
            {
                BulletPrefab = bulletPrefab,
                AttackDamage = math.max(0f, authoring.AttackDamage),
                AttackCooldown = math.max(0.01f, authoring.AttackCooldown),
                AttackRange = attackRange,
                StoppingDistance = stoppingDistance,
                BulletSpeed = math.max(0f, authoring.BulletSpeed),
                BulletLifetime = math.max(0.1f, authoring.BulletLifetime),
                BulletSpawnDistance = math.max(0f, authoring.BulletSpawnDistance),
            });
            AddComponent(entity, new RangedEnemyCooldown
            {
                NextAttackTime = 0d,
            });
        }
    }
}
#endregion

#region System阶段
// 远程敌人持续接近玩家，并在距离 b 附近停止；玩家靠近时会后退保持最小距离。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
[UpdateBefore(typeof(CharacterMoveSystem))]
[BurstCompile]
public partial struct YuanChengEnemyMoveSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerTag>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
        var playerPosition = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;
        var playerDeadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true);
        var playerIsDead = playerDeadLookup.HasComponent(playerEntity) &&
                           playerDeadLookup.IsComponentEnabled(playerEntity);
        var deltaTime = SystemAPI.Time.DeltaTime;

        state.Dependency = new RangedEnemyMoveJob
        {
            PlayerPosition = playerPosition,
            PlayerIsDead = playerIsDead,
            DeltaTime = deltaTime,
        }.ScheduleParallel(state.Dependency);
    }
}
#endregion

#region Job阶段
[BurstCompile]
[WithAll(typeof(EnemyTag))]
[WithNone(typeof(CharacterDead), typeof(SinglePlayerAStarMeleeTag))]
public partial struct RangedEnemyMoveJob : IJobEntity
{
    public float3 PlayerPosition;
    public bool PlayerIsDead;
    public float DeltaTime;

    public void Execute(
        ref CharacterMoveDirection moveDirection,
        in LocalTransform transform,
        in CharacterMoveSpeed moveSpeed,
        in RangedEnemyData rangedData)
    {
        if (PlayerIsDead)
        {
            moveDirection.Value = float3.zero;
            return;
        }

        var offset = PlayerPosition - transform.Position;
        var planarOffset = new float2(offset.x, offset.z);
        var distance = math.length(planarOffset);
        var directionToPlayer = math.normalizesafe(planarOffset);
        var stopDistance = rangedData.StoppingDistance;
        var moveStep = math.max(0f, moveSpeed.Value * DeltaTime);

        // 预留一个移动步长，避免本帧跨过停止距离 b。
        if (distance > stopDistance + moveStep)
        {
            moveDirection.Value = new float3(directionToPlayer.x, directionToPlayer.y, 0f);
        }
        else if (stopDistance > 0f && distance < stopDistance - moveStep)
        {
            moveDirection.Value = new float3(-directionToPlayer.x, -directionToPlayer.y, 0f);
        }
        else
        {
            moveDirection.Value = float3.zero;
        }
    }
}
#endregion

// 远程敌人进入攻击范围 a 后，按冷却时间向玩家发射一枚子弹。
#region System阶段
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(YuanChengEnemyMoveSystem))]
[UpdateAfter(typeof(CharacterMoveSystem))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct YuanChengEnemyAttackSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerTag>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
        var playerPosition = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;
        var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true);
        if (deadLookup.HasComponent(playerEntity) && deadLookup.IsComponentEnabled(playerEntity))
        {
            return;
        }

        var invulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>(true);
        if (invulnerabilityLookup.HasComponent(playerEntity) &&
            invulnerabilityLookup[playerEntity].RemainingTime > 0f)
        {
            return;
        }

        var elapsedTime = SystemAPI.Time.ElapsedTime;
        var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        foreach (var (cooldown, rangedData, transform) in
                 SystemAPI.Query<RefRW<RangedEnemyCooldown>, RangedEnemyData, LocalTransform>()
                     .WithAll<EnemyTag>()
                     .WithNone<CharacterDead>())
        {
            if (rangedData.BulletPrefab == Entity.Null ||
                !state.EntityManager.Exists(rangedData.BulletPrefab) ||
                cooldown.ValueRO.NextAttackTime > elapsedTime)
            {
                continue;
            }

            var offset = playerPosition - transform.Position;
            var planarOffset = new float2(offset.x, offset.z);
            var distanceSq = math.lengthsq(planarOffset);
            if (distanceSq >= rangedData.AttackRange * rangedData.AttackRange)
            {
                continue;
            }

            var direction = math.normalizesafe(new float3(planarOffset.x, 0f, planarOffset.y));
            if (math.lengthsq(direction) < 0.0001f)
            {
                continue;
            }

            var bullet = ecb.Instantiate(rangedData.BulletPrefab);
            var bulletTransform = SystemAPI.GetComponent<LocalTransform>(rangedData.BulletPrefab);
            bulletTransform.Position = transform.Position + direction * rangedData.BulletSpawnDistance;
            bulletTransform.Rotation = quaternion.LookRotationSafe(direction, math.up());
            ecb.SetComponent(bullet, bulletTransform);
            ecb.SetComponent(bullet, new YuanChengEnemyBulletData
            {
                MoveSpeed = rangedData.BulletSpeed,
                AttackDamage = rangedData.AttackDamage,
            });
            ecb.SetComponent(bullet, new YuanChengEnemyBulletLifetime
            {
                RemainingTime = rangedData.BulletLifetime,
            });

            cooldown.ValueRW.NextAttackTime = elapsedTime + rangedData.AttackCooldown;
        }
    }
}
#endregion
