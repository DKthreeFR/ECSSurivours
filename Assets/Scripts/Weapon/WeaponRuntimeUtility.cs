using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

/// <summary>武器的纯值构造和首次获得时的辅助状态；调用方保留自己的数值约束。</summary>
public static class WeaponRuntimeUtility
{
    public static ShotgunWeapon Shotgun(FixedString64Bytes id, Entity prefab,
        float cooldown, float3 detection, float speed, int damage) => new ShotgunWeapon
    {
        WeaponId = id, BulletPrefab = prefab, CoolDownTime = cooldown,
        DetectionSize = detection, BulletMoveSpeed = speed, BulletAttackDamage = damage,
        CollisionFilter = EnemyFilter()
    };

    public static StraightBulletWeapon Straight(FixedString64Bytes id, Entity prefab,
        float cooldown, float3 detection, float speed, int damage) => new StraightBulletWeapon
    {
        WeaponId = id, BulletPrefab = prefab, CoolDownTime = cooldown,
        DetectionSize = detection, BulletMoveSpeed = speed, BulletAttackDamage = damage,
        CollisionFilter = EnemyFilter()
    };

    public static CircleBulletWeapon Circle(FixedString64Bytes id, Entity prefab,
        int damage, float rotation, float distance, int count) => new CircleBulletWeapon
    {
        WeaponId = id, BulletPrefab = prefab, AttackDamage = damage,
        RotationSpeed = rotation, OrbitDistance = distance, OrbitCount = count
    };

    public static AreaBulletWeapon Area(FixedString64Bytes id, Entity prefab,
        int damage, float cooldown, float range) => new AreaBulletWeapon
    {
        WeaponId = id, AreaPrefab = prefab, AttackDamage = damage,
        AttackCooldown = cooldown, AttackRange = range, CollisionFilter = EnemyFilter()
    };

    // 只补缺失组件，升级时不重置冷却或丢失已有领域、环绕物引用。
    public static void EnsureSupport(EntityManager manager, Entity player, PlayerWeaponOptionType type)
    {
        switch (type)
        {
            case PlayerWeaponOptionType.Shotgun:
                if (!manager.HasComponent<ShotgunWeaponCooldown>(player))
                    manager.AddComponentData(player, new ShotgunWeaponCooldown());
                break;
            case PlayerWeaponOptionType.Straight:
                if (!manager.HasComponent<StraightBulletWeaponCooldown>(player))
                    manager.AddComponentData(player, new StraightBulletWeaponCooldown());
                break;
            case PlayerWeaponOptionType.Circle:
                if (!manager.HasBuffer<CircleBulletWeaponOrbitReference>(player))
                    manager.AddBuffer<CircleBulletWeaponOrbitReference>(player);
                break;
            case PlayerWeaponOptionType.Area:
                if (!manager.HasComponent<AreaBulletWeaponReference>(player))
                    manager.AddComponentData(player, new AreaBulletWeaponReference { AreaEntity = Entity.Null });
                if (!manager.HasComponent<AreaBulletWeaponCooldown>(player))
                    manager.AddComponentData(player, new AreaBulletWeaponCooldown());
                break;
        }
    }

    private static CollisionFilter EnemyFilter()
    {
        var layer = LayerMask.NameToLayer("Enemy");
        return new CollisionFilter
        {
            BelongsTo = uint.MaxValue,
            CollidesWith = layer < 0 ? 0u : (uint)(1 << layer)
        };
    }
}
