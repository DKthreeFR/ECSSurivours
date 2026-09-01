#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

/// <summary>
/// 把服务端确认的武器列表应用到本地玩家 ECS。
/// 服务端只发送纯数值；这里负责找到本地烘焙预制体，并创建或更新对应武器组件。
/// </summary>
public static class NetworkWeaponRuntimeApplier
{
    /// <summary>应用服务端返回的完整武器列表，支持首次获得和重复升级。</summary>
    public static void Apply(Entity player, IReadOnlyList<NetworkWeaponRuntimeSnapshot> weapons)
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated || player == Entity.Null ||
            !world.EntityManager.Exists(player) || weapons == null)
        {
            return;
        }

        var entityManager = world.EntityManager;
        if (!TryGetOptions(entityManager, out var options))
        {
            return;
        }

        foreach (var weapon in weapons)
        {
            if (weapon == null || !TryFind(options, weapon.WeaponId, out var option))
            {
                continue;
            }

            switch (option.Type)
            {
                case PlayerWeaponOptionType.Straight:
                    ApplyStraight(entityManager, player, option, weapon);
                    break;
                case PlayerWeaponOptionType.Circle:
                    ApplyCircle(entityManager, player, option, weapon);
                    break;
                case PlayerWeaponOptionType.Area:
                    ApplyArea(entityManager, player, option, weapon);
                    break;
            }
        }
    }

    private static void ApplyStraight(EntityManager manager, Entity player,
        PlayerWeaponOption option, NetworkWeaponRuntimeSnapshot value)
    {
        var weapon = new StraightBulletWeapon
        {
            WeaponId = new FixedString64Bytes(value.WeaponId),
            BulletPrefab = option.BulletPrefab,
            CoolDownTime = value.Cooldown,
            DetectionSize = new float3(value.DetectionSize),
            BulletMoveSpeed = value.BulletMoveSpeed,
            BulletAttackDamage = value.AttackDamage,
            CollisionFilter = EnemyFilter()
        };
        SetOrAdd(manager, player, weapon);
        // 升级不应该重置已经走到一半的冷却；只有首次获得时才补上冷却组件。
        if (!manager.HasComponent<StraightBulletWeaponCooldown>(player))
        {
            manager.AddComponentData(player, new StraightBulletWeaponCooldown());
        }
    }

    private static void ApplyCircle(EntityManager manager, Entity player,
        PlayerWeaponOption option, NetworkWeaponRuntimeSnapshot value)
    {
        var weapon = new CircleBulletWeapon
        {
            WeaponId = new FixedString64Bytes(value.WeaponId),
            BulletPrefab = option.BulletPrefab,
            AttackDamage = value.AttackDamage,
            RotationSpeed = value.RotationSpeed,
            OrbitDistance = value.OrbitDistance,
            OrbitCount = math.max(1, value.OrbitCount)
        };
        SetOrAdd(manager, player, weapon);
        if (!manager.HasBuffer<CircleBulletWeaponOrbitReference>(player))
        {
            manager.AddBuffer<CircleBulletWeaponOrbitReference>(player);
        }
    }

    private static void ApplyArea(EntityManager manager, Entity player,
        PlayerWeaponOption option, NetworkWeaponRuntimeSnapshot value)
    {
        var weapon = new AreaBulletWeapon
        {
            WeaponId = new FixedString64Bytes(value.WeaponId),
            AreaPrefab = option.BulletPrefab,
            AttackDamage = value.AttackDamage,
            AttackCooldown = value.Cooldown,
            AttackRange = value.AttackRange,
            CollisionFilter = EnemyFilter()
        };
        SetOrAdd(manager, player, weapon);
        // 已有领域实体时必须保留它的引用。否则升级会让系统误以为没有领域，
        // 创建新的视觉实体，而原来的领域仍留在场上。
        if (!manager.HasComponent<AreaBulletWeaponReference>(player))
        {
            manager.AddComponentData(player, new AreaBulletWeaponReference { AreaEntity = Entity.Null });
        }

        if (!manager.HasComponent<AreaBulletWeaponCooldown>(player))
        {
            manager.AddComponentData(player, new AreaBulletWeaponCooldown());
        }
    }

    private static bool TryGetOptions(EntityManager manager, out DynamicBuffer<PlayerWeaponOption> options)
    {
        options = default;
        var query = manager.CreateEntityQuery(ComponentType.ReadOnly<PlayerSpawnRequest>());
        if (!query.TryGetSingletonEntity<PlayerSpawnRequest>(out var entity) ||
            !manager.HasBuffer<PlayerWeaponOption>(entity))
        {
            query.Dispose();
            return false;
        }

        options = manager.GetBuffer<PlayerWeaponOption>(entity);
        query.Dispose();
        return true;
    }

    private static bool TryFind(DynamicBuffer<PlayerWeaponOption> options, string weaponId,
        out PlayerWeaponOption option)
    {
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].WeaponId.ToString() == weaponId)
            {
                option = options[index];
                return true;
            }
        }

        option = default;
        return false;
    }

    private static void SetOrAdd<T>(EntityManager manager, Entity entity, T value)
        where T : unmanaged, IComponentData
    {
        if (manager.HasComponent<T>(entity)) manager.SetComponentData(entity, value);
        else manager.AddComponentData(entity, value);
    }

    private static CollisionFilter EnemyFilter()
    {
        var layer = UnityEngine.LayerMask.NameToLayer("Enemy");
        return new CollisionFilter
        {
            BelongsTo = uint.MaxValue,
            CollidesWith = layer < 0 ? 0u : (uint)math.pow(2, layer),
            GroupIndex = 0
        };
    }
}
#endif
