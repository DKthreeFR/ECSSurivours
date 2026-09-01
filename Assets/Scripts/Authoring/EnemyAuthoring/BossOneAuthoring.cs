using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;

#region 组件
// 第一种 Boss 的远程弹幕配置。近战攻击仍使用 EnemyAttackData 和 EnemyAttackSystem。
public struct BossOneData : IComponentData
{
    // Boss 的显示名称，使用 FixedString 以满足 ECS 组件必须为 unmanaged 的要求。
    public FixedString64Bytes BossName;
    public Entity BulletPrefab;
    public float BarrageDamage;
    public float BarrageCooldown;
    public int BarrageBulletCount;
    public float BulletSpeed;
    public float BulletLifetime;
    public float BulletSpawnDistance;
}

// Boss 弹幕的下一次可发射时间。
public struct BossOneCooldown : IComponentData
{
    public double NextBarrageTime;
}
#endregion

#region Baker阶段
// 第一种 Boss：高生命近战追踪 + 周期性环形远程弹幕。
[RequireComponent(typeof(CharacterAuthoring), typeof(ExperienceAndGoldAuthoring))]
public class BossOneAuthoring : MonoBehaviour
{
    [Header("Boss名称")]
    public string BossName = "BossOne";

    [Header("近战攻击")]
    public float ContactDamage = 40f;
    public float ContactCooldown = 1f;

    [Header("远程环形弹幕")]
    public GameObject BulletPrefab;
    public float BarrageDamage = 15f;
    public float BarrageCooldown = 3f;
    [Min(1)] public int BarrageBulletCount = 8;
    public float BulletSpeed = 8f;
    public float BulletLifetime = 8f;
    public float BulletSpawnDistance = 0.8f;

    private class Baker : Baker<BossOneAuthoring>
    {
        public override void Bake(BossOneAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            var bulletPrefab = authoring.BulletPrefab == null
                ? Entity.Null
                : GetEntity(authoring.BulletPrefab, TransformUsageFlags.Dynamic);

            if (authoring.BulletPrefab == null)
            {
                Debug.LogError("BossOne 缺少 YuanChengEnemyBullet 预制体引用，无法发射远程弹幕。", authoring);
            }

            AddComponent<EnemyTag>(entity);
            // Boss 的移动进入单机 A* 查询；EnemyAttackSystem 和弹幕系统仍独立运行。
            AddComponent<SinglePlayerAStarMeleeTag>(entity);
            AddComponent(entity, new EnemyAttackData
            {
                attackDamageValue = math.max(0f, authoring.ContactDamage),
                CoolDownTime = math.max(0.01f, authoring.ContactCooldown),
            });
            AddComponent<EnemyCooldownExpirationTimestamp>(entity);
            SetComponentEnabled<EnemyCooldownExpirationTimestamp>(entity, false);

            AddComponent(entity, new BossOneData
            {
                BossName = new FixedString64Bytes(authoring.BossName ?? string.Empty),
                BulletPrefab = bulletPrefab,
                BarrageDamage = math.max(0f, authoring.BarrageDamage),
                BarrageCooldown = math.max(0.01f, authoring.BarrageCooldown),
                BarrageBulletCount = math.max(1, authoring.BarrageBulletCount),
                BulletSpeed = math.max(0f, authoring.BulletSpeed),
                BulletLifetime = math.max(0.1f, authoring.BulletLifetime),
                BulletSpawnDistance = math.max(0f, authoring.BulletSpawnDistance),
            });
            AddComponent(entity, new BossOneCooldown
            {
                NextBarrageTime = 0d,
            });
        }
    }
}
#endregion

#region System阶段
// Boss 周期性向四周发射弹幕。弹幕本身复用 YuanChengEnemyBullet 的移动、命中和销毁逻辑。
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
public partial struct BossOneBarrageSystem : ISystem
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

        foreach (var (cooldown, bossData, transform) in
                 SystemAPI.Query<RefRW<BossOneCooldown>, BossOneData, LocalTransform>()
                     .WithAll<EnemyTag>()
                     .WithNone<CharacterDead>())
        {
            if (bossData.BulletPrefab == Entity.Null ||
                !state.EntityManager.Exists(bossData.BulletPrefab) ||
                cooldown.ValueRO.NextBarrageTime > elapsedTime)
            {
                continue;
            }

            if (!state.EntityManager.HasComponent<YuanChengEnemyBulletData>(bossData.BulletPrefab) ||
                !state.EntityManager.HasComponent<YuanChengEnemyBulletLifetime>(bossData.BulletPrefab))
            {
                continue;
            }

            var toPlayer = playerPosition - transform.Position;
            var playerAngle = math.atan2(toPlayer.z, toPlayer.x);
            var angleStep = math.TAU / bossData.BarrageBulletCount;
            var bulletPrefabTransform = state.EntityManager.GetComponentData<LocalTransform>(bossData.BulletPrefab);

            for (var bulletIndex = 0; bulletIndex < bossData.BarrageBulletCount; bulletIndex++)
            {
                var angle = playerAngle + angleStep * bulletIndex;
                var direction = new float3(math.cos(angle), 0f, math.sin(angle));
                var bullet = ecb.Instantiate(bossData.BulletPrefab);
                var bulletTransform = bulletPrefabTransform;
                bulletTransform.Position = transform.Position + direction * bossData.BulletSpawnDistance;
                bulletTransform.Rotation = quaternion.LookRotationSafe(direction, math.up());
                ecb.SetComponent(bullet, bulletTransform);
                ecb.SetComponent(bullet, new YuanChengEnemyBulletData
                {
                    MoveSpeed = bossData.BulletSpeed,
                    AttackDamage = bossData.BarrageDamage,
                });
                ecb.SetComponent(bullet, new YuanChengEnemyBulletLifetime
                {
                    RemainingTime = bossData.BulletLifetime,
                });
            }

            cooldown.ValueRW.NextBarrageTime = elapsedTime + bossData.BarrageCooldown;
        }
    }
}
#endregion
