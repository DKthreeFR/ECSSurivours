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
    /// <summary>
    /// 记录本地玩家刚生成时的基础属性。联机重新开始保留同一个 ECS 玩家实体，
    /// 不能依赖重新实例化来撤销道具加成；此快照让不同角色都能恢复自己的初始值。
    /// </summary>
    public static void EnsureLocalMatchBaseline(EntityManager entityManager, Entity player)
    {
        if (player == Entity.Null || !entityManager.Exists(player) ||
            entityManager.HasComponent<NetworkLocalMatchBaseline>(player))
        {
            return;
        }

        var baseline = new NetworkLocalMatchBaseline();
        if (entityManager.HasComponent<CharacterMaxHp>(player))
        {
            baseline.HasHealth = true;
            baseline.MaxHp = entityManager.GetComponentData<CharacterMaxHp>(player).Value;
            baseline.CurrentHp = entityManager.HasComponent<CharacterCurrentHp>(player)
                ? entityManager.GetComponentData<CharacterCurrentHp>(player).Value
                : baseline.MaxHp;
        }

        if (entityManager.HasComponent<CharacterMoveSpeed>(player))
        {
            baseline.HasMoveSpeed = true;
            baseline.MoveSpeed = entityManager.GetComponentData<CharacterMoveSpeed>(player).Value;
        }

        if (entityManager.HasComponent<PlayerExpPickInfo>(player))
        {
            var pickup = entityManager.GetComponentData<PlayerExpPickInfo>(player);
            baseline.HasPickup = true;
            baseline.PickupRadius = pickup.AttractionRadius;
            baseline.PickupSpeed = pickup.AttractionSpeed;
        }

        if (entityManager.HasComponent<PlayerRespawnState>(player))
        {
            baseline.HasRespawnState = true;
            baseline.RespawnState = entityManager.GetComponentData<PlayerRespawnState>(player);
        }

        entityManager.AddComponentData(player, baseline);
    }

    /// <summary>
    /// 在服务端确认新一局开始后清理本地上一局运行时状态。
    /// 远端玩家会由远端显示系统重建；本地玩家不会销毁重生，因此必须显式销毁这些实体。
    /// </summary>
    public static void ResetLocalMatch(EntityManager entityManager, Entity player,
        IReadOnlyList<NetworkWeaponRuntimeSnapshot> authoritativeWeapons)
    {
        if (player == Entity.Null || !entityManager.Exists(player))
        {
            return;
        }

        // 环绕攻击、物理触发和子弹移动可能仍有 Job 在读旧组件；先完成它们，
        // 再做结构变化，防止旧一局的攻击在新一局第一帧继续执行。
        entityManager.CompleteAllTrackedJobs();
        DestroyOwnedStraightBullets(entityManager, player);
        DestroyCircleDisplays(entityManager, player);
        DestroyAreaDisplay(entityManager, player);
        RemoveWeaponRuntimeComponents(entityManager, player);
        ClearCombatIntents(entityManager, player);
        RestoreLocalMatchBaseline(entityManager, player);
        RestoreOwnedCards(entityManager, player, authoritativeWeapons);
    }

    /// <summary>应用服务端返回的完整武器列表，支持首次获得和重复升级。</summary>
    public static void Apply(Entity player, IReadOnlyList<NetworkWeaponRuntimeSnapshot> weapons)
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
        {
            return;
        }

        Apply(world.EntityManager, player, weapons);
    }

    /// <summary>
    /// 在已知 ECS World 的系统内应用服务端武器状态，避免依赖默认 World。
    /// </summary>
    public static void Apply(EntityManager entityManager, Entity player,
        IReadOnlyList<NetworkWeaponRuntimeSnapshot> weapons)
    {
        if (player == Entity.Null || !entityManager.Exists(player) || weapons == null)
        {
            return;
        }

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

    /// <summary>销毁本地玩家仍在飞行的旧直线子弹，避免它们跨越新局命中第 1 波敌人。</summary>
    private static void DestroyOwnedStraightBullets(EntityManager entityManager, Entity player)
    {
        using var bullets = entityManager.CreateEntityQuery(ComponentType.ReadOnly<StraightBulletData>())
            .ToEntityArray(Allocator.Temp);
        foreach (var bullet in bullets)
        {
            if (entityManager.Exists(bullet) &&
                entityManager.GetComponentData<StraightBulletData>(bullet).Owner == player)
            {
                entityManager.DestroyEntity(bullet);
            }
        }
    }

    /// <summary>销毁环绕物并移除其引用 Buffer，不能只移除玩家武器组件。</summary>
    private static void DestroyCircleDisplays(EntityManager entityManager, Entity player)
    {
        if (!entityManager.HasBuffer<CircleBulletWeaponOrbitReference>(player))
        {
            return;
        }

        var references = entityManager.GetBuffer<CircleBulletWeaponOrbitReference>(player);
        for (var index = 0; index < references.Length; index++)
        {
            var orbit = references[index].OrbitEntity;
            if (orbit != Entity.Null && entityManager.Exists(orbit))
            {
                entityManager.DestroyEntity(orbit);
            }
        }

        references.Clear();
    }

    /// <summary>销毁领域实体；它拥有碰撞体和攻击逻辑，不能只隐藏渲染。</summary>
    private static void DestroyAreaDisplay(EntityManager entityManager, Entity player)
    {
        if (!entityManager.HasComponent<AreaBulletWeaponReference>(player))
        {
            return;
        }

        var area = entityManager.GetComponentData<AreaBulletWeaponReference>(player).AreaEntity;
        if (area != Entity.Null && entityManager.Exists(area))
        {
            entityManager.DestroyEntity(area);
        }
    }

    /// <summary>移除上一局的三类武器及其冷却、引用状态。</summary>
    private static void RemoveWeaponRuntimeComponents(EntityManager entityManager, Entity player)
    {
        RemoveIfPresent<StraightBulletWeapon>(entityManager, player);
        RemoveIfPresent<StraightBulletWeaponCooldown>(entityManager, player);
        RemoveIfPresent<CircleBulletWeapon>(entityManager, player);
        // CircleBulletWeaponOrbitReference 是 Buffer 组件，不属于 IComponentData 泛型约束；
        // DestroyCircleDisplays 已清空它。保留空 Buffer 也能让后续重新获得环绕武器时直接复用。
        RemoveIfPresent<AreaBulletWeapon>(entityManager, player);
        RemoveIfPresent<AreaBulletWeaponReference>(entityManager, player);
        RemoveIfPresent<AreaBulletWeaponCooldown>(entityManager, player);
    }

    private static void RemoveIfPresent<T>(EntityManager entityManager, Entity entity)
        where T : unmanaged, IComponentData
    {
        if (entityManager.HasComponent<T>(entity))
        {
            entityManager.RemoveComponent<T>(entity);
        }
    }

    /// <summary>新局不能携带上一局在 MonoBehaviour Update 中尚未发送的命中或开火意图。</summary>
    private static void ClearCombatIntents(EntityManager entityManager, Entity player)
    {
        if (entityManager.HasBuffer<NetworkEnemyHitIntent>(player))
        {
            entityManager.GetBuffer<NetworkEnemyHitIntent>(player).Clear();
        }

        if (entityManager.HasBuffer<NetworkWeaponFireIntent>(player))
        {
            entityManager.GetBuffer<NetworkWeaponFireIntent>(player).Clear();
        }
    }

    /// <summary>还原玩家生成时捕获的生命、移速、拾取和复活基础状态。</summary>
    private static void RestoreLocalMatchBaseline(EntityManager entityManager, Entity player)
    {
        if (!entityManager.HasComponent<NetworkLocalMatchBaseline>(player))
        {
            return;
        }

        var baseline = entityManager.GetComponentData<NetworkLocalMatchBaseline>(player);
        if (baseline.HasHealth)
        {
            if (entityManager.HasComponent<CharacterMaxHp>(player))
            {
                entityManager.SetComponentData(player, new CharacterMaxHp { Value = baseline.MaxHp });
            }

            if (entityManager.HasComponent<CharacterCurrentHp>(player))
            {
                entityManager.SetComponentData(player, new CharacterCurrentHp { Value = baseline.CurrentHp });
            }
        }

        if (baseline.HasMoveSpeed && entityManager.HasComponent<CharacterMoveSpeed>(player))
        {
            entityManager.SetComponentData(player, new CharacterMoveSpeed { Value = baseline.MoveSpeed });
        }

        if (baseline.HasPickup && entityManager.HasComponent<PlayerExpPickInfo>(player))
        {
            var pickup = entityManager.GetComponentData<PlayerExpPickInfo>(player);
            pickup.AttractionRadius = baseline.PickupRadius;
            pickup.AttractionSpeed = baseline.PickupSpeed;
            entityManager.SetComponentData(player, pickup);
        }

        if (baseline.HasRespawnState && entityManager.HasComponent<PlayerRespawnState>(player))
        {
            entityManager.SetComponentData(player, baseline.RespawnState);
        }

        if (entityManager.HasComponent<CharacterMoveDirection>(player))
        {
            entityManager.SetComponentData(player, new CharacterMoveDirection());
        }

        if (entityManager.HasComponent<PhysicsVelocity>(player))
        {
            entityManager.SetComponentData(player, new PhysicsVelocity());
        }

        if (entityManager.HasComponent<CharacterDead>(player))
        {
            entityManager.SetComponentEnabled<CharacterDead>(player, false);
        }

        if (entityManager.HasComponent<PlayerGameOver>(player))
        {
            entityManager.SetComponentEnabled<PlayerGameOver>(player, false);
        }
    }

    /// <summary>
    /// 背包 UI 的数据源不是服务端直接下发的卡牌列表，必须在新局清空并根据当前权威武器
    /// 重新登记初始武器卡，否则道具和武器图标会一直保留上一局内容。
    /// </summary>
    private static void RestoreOwnedCards(EntityManager entityManager, Entity player,
        IReadOnlyList<NetworkWeaponRuntimeSnapshot> authoritativeWeapons)
    {
        if (!entityManager.HasBuffer<PlayerOwnedCard>(player))
        {
            return;
        }

        var owned = entityManager.GetBuffer<PlayerOwnedCard>(player);
        owned.Clear();
        if (authoritativeWeapons == null)
        {
            return;
        }

        foreach (var weapon in authoritativeWeapons)
        {
            if (weapon == null || string.IsNullOrEmpty(weapon.WeaponId) ||
                !PlayerOwnedCardUtility.TryGetInitialWeaponRecord(
                    player, weapon.WeaponId, entityManager, out var initialCard))
            {
                continue;
            }

            var alreadyAdded = false;
            for (var index = 0; index < owned.Length; index++)
            {
                if (owned[index].CardId == initialCard.CardId)
                {
                    alreadyAdded = true;
                    break;
                }
            }

            if (!alreadyAdded)
            {
                owned.Add(initialCard);
            }
        }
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

/// <summary>本地玩家跨联机对局保留时，用于恢复本角色自身的初始数值。</summary>
public struct NetworkLocalMatchBaseline : IComponentData
{
    public bool HasHealth;
    public float MaxHp;
    public float CurrentHp;
    public bool HasMoveSpeed;
    public float MoveSpeed;
    public bool HasPickup;
    public float PickupRadius;
    public float PickupSpeed;
    public bool HasRespawnState;
    public PlayerRespawnState RespawnState;
}
#endif
