#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Scenes;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 记录远端玩家当前选择的武器，以及该武器在本地 ECS 中创建的第一个显示实体。
/// WeaponId 来自服务端；WeaponEntity 只是本地表现对象，不会通过网络传输。
/// </summary>
public struct NetworkRemoteWeaponDisplay : IComponentData
{
    /// <summary>远端玩家全部武器状态的签名；签名未变化时不重建表现实体。</summary>
    public long Signature;
    public FixedString64Bytes WeaponId;
    public Entity WeaponEntity;
}

/// <summary>记录一个远端武器显示实体。环绕武器会有多个元素。</summary>
public struct NetworkRemoteWeaponDisplayEntity : IBufferElementData
{
    /// <summary>该显示实体所属的武器，支持一个玩家拥有多把武器。</summary>
    public FixedString64Bytes WeaponId;
    public Entity Value;
}

/// <summary>
/// 根据服务端确认的 WeaponId 创建远端武器的本地表现。
/// 这里只创建模型，不给远端玩家增加 PlayerTag，也不让显示实体参与伤害计算。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkRemotePlayerSpawnSystem))]
public partial struct NetworkRemoteWeaponDisplaySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    /// <summary>
    /// 每帧检查远端成员的完整武器列表。首次获得、购买新武器或武器升级时重建显示实体。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var membersEntity) ||
            !SystemAPI.TryGetSingletonEntity<PlayerSpawnRequest>(out var spawnEntity))
        {
            return;
        }

        var roomState = entityManager.GetComponentData<NetworkRoomMembersState>(membersEntity);
        if (!roomState.IsValid || !entityManager.HasBuffer<NetworkRoomMember>(membersEntity) ||
            !entityManager.HasBuffer<NetworkRoomWeapon>(membersEntity) ||
            !entityManager.HasBuffer<PlayerWeaponOption>(spawnEntity))
        {
            return;
        }

        // Instantiate/Destroy 会产生结构变化，所以不能在修改 ECS 的过程中继续持有 DynamicBuffer。
        // 先把网络状态和烘焙配置复制到临时 NativeList，后续重建阶段只使用这些副本。
        using var memberCopy = new NativeList<NetworkRoomMember>(Allocator.Temp);
        using var weaponCopy = new NativeList<NetworkRoomWeapon>(Allocator.Temp);
        using var optionCopy = new NativeList<PlayerWeaponOption>(Allocator.Temp);
        CopyBuffer(entityManager.GetBuffer<NetworkRoomMember>(membersEntity), memberCopy);
        CopyBuffer(entityManager.GetBuffer<NetworkRoomWeapon>(membersEntity), weaponCopy);
        CopyBuffer(entityManager.GetBuffer<PlayerWeaponOption>(spawnEntity), optionCopy);
        using var pending = new NativeList<PendingMultiDisplay>(Allocator.Temp);

        // 查询阶段只收集待处理项。离开查询后再修改 ECS 结构，避免迭代器失效。
        foreach (var (player, display, remoteEntity) in
                 SystemAPI.Query<RefRO<NetworkRoomPlayer>, RefRO<NetworkRemoteWeaponDisplay>>()
                     .WithAll<RemotePlayerTag>()
                     .WithEntityAccess())
        {
            var signature = GetWeaponSignature(memberCopy, weaponCopy,
                player.ValueRO.RoomPlayerId, out var firstWeaponId, out var hasWeapon);
            if (!hasWeapon)
            {
                continue;
            }

            var hasDisplayBuffer = entityManager.HasBuffer<NetworkRemoteWeaponDisplayEntity>(remoteEntity);
            var currentEntities = hasDisplayBuffer
                ? entityManager.GetBuffer<NetworkRemoteWeaponDisplayEntity>(remoteEntity)
                : default;
            if (display.ValueRO.Signature == signature &&
                (!HasResidentWeapon(memberCopy, weaponCopy, optionCopy,
                        player.ValueRO.RoomPlayerId) ||
                 HasValidDisplayEntities(entityManager, hasDisplayBuffer, currentEntities,
                     display.ValueRO.WeaponEntity)))
            {
                continue;
            }

            pending.Add(new PendingMultiDisplay
            {
                RemoteEntity = remoteEntity,
                RoomPlayerId = player.ValueRO.RoomPlayerId,
                PreviousWeaponEntity = display.ValueRO.WeaponEntity,
                WeaponId = firstWeaponId,
                Signature = signature,
            });
        }

        for (var index = 0; index < pending.Length; index++)
        {
            RebuildDisplays(entityManager, pending[index], memberCopy, weaponCopy, optionCopy);
        }
    }

    private struct PendingMultiDisplay
    {
        public Entity RemoteEntity;
        public long RoomPlayerId;
        public Entity PreviousWeaponEntity;
        public FixedString64Bytes WeaponId;
        public long Signature;
    }

    private struct CreatedDisplay
    {
        public FixedString64Bytes WeaponId;
        public Entity Entity;
    }

    private static void CopyBuffer<T>(DynamicBuffer<T> source, NativeList<T> target)
        where T : unmanaged, IBufferElementData
    {
        for (var index = 0; index < source.Length; index++)
        {
            target.Add(source[index]);
        }
    }

    /// <summary>计算一个远端玩家全部武器的签名，购买新武器或升级参数都会改变它。</summary>
    private static long GetWeaponSignature(
        NativeList<NetworkRoomMember> members,
        NativeList<NetworkRoomWeapon> weapons,
        long roomPlayerId,
        out FixedString64Bytes firstWeaponId,
        out bool hasWeapon)
    {
        var signature = roomPlayerId;
        firstWeaponId = default;
        hasWeapon = false;

        for (var index = 0; index < weapons.Length; index++)
        {
            var weapon = weapons[index];
            if (weapon.RoomPlayerId != roomPlayerId) continue;
            if (!hasWeapon) firstWeaponId = weapon.WeaponId;
            hasWeapon = true;
            signature = Mix(signature, weapon.WeaponId.GetHashCode());
            signature = Mix(signature, weapon.Level);
            signature = Mix(signature, weapon.AttackDamage);
            signature = Mix(signature, weapon.Cooldown.GetHashCode());
            signature = Mix(signature, weapon.DetectionSize.GetHashCode());
            signature = Mix(signature, weapon.BulletMoveSpeed.GetHashCode());
            signature = Mix(signature, weapon.RotationSpeed.GetHashCode());
            signature = Mix(signature, weapon.OrbitDistance.GetHashCode());
            signature = Mix(signature, weapon.OrbitCount);
            signature = Mix(signature, weapon.AttackRange.GetHashCode());
        }

        // 进入游戏的第一份房间快照可能先到、武器运行时 Buffer 后到，兼容这个短暂窗口。
        if (!hasWeapon && TryGetWeaponId(members, roomPlayerId, out firstWeaponId))
        {
            hasWeapon = true;
            signature = Mix(signature, firstWeaponId.GetHashCode());
        }

        return signature;
    }

    private static long Mix(long value, int part)
    {
        return unchecked(value * 31L + part);
    }

    /// <summary>销毁旧表现并为远端玩家创建全部常驻武器；直线武器等待开火事件。</summary>
    private static void RebuildDisplays(
        EntityManager entityManager,
        PendingMultiDisplay pending,
        NativeList<NetworkRoomMember> members,
        NativeList<NetworkRoomWeapon> weapons,
        NativeList<PlayerWeaponOption> options)
    {
        if (!entityManager.Exists(pending.RemoteEntity)) return;
        DestroyPreviousDisplay(entityManager, pending.RemoteEntity, pending.PreviousWeaponEntity);

        using var created = new NativeList<CreatedDisplay>(Allocator.Temp);
        var hasRuntime = false;
        for (var index = 0; index < weapons.Length; index++)
        {
            var runtime = weapons[index];
            if (runtime.RoomPlayerId != pending.RoomPlayerId) continue;
            hasRuntime = true;
            if (!TryFindWeapon(options, runtime.WeaponId, out var option) ||
                !NetworkWeaponEcsUtility.Exists(entityManager, option.BulletPrefab))
            {
                continue;
            }

            ApplyRuntimeValue(ref option, runtime);
            CreateWeaponDisplays(entityManager, pending.RemoteEntity, runtime.WeaponId,
                option, created);
        }

        if (!hasRuntime && TryGetWeaponId(members, pending.RoomPlayerId, out var initialId) &&
            TryFindWeapon(options, initialId, out var initialOption) &&
            NetworkWeaponEcsUtility.Exists(entityManager, initialOption.BulletPrefab))
        {
            CreateWeaponDisplays(entityManager, pending.RemoteEntity, initialId,
                initialOption, created);
        }

        // 所有结构变化结束后再取得 Buffer，避免 DynamicBuffer 句柄失效。
        var displayBuffer = entityManager.GetBuffer<NetworkRemoteWeaponDisplayEntity>(pending.RemoteEntity);
        for (var index = 0; index < created.Length; index++)
        {
            displayBuffer.Add(new NetworkRemoteWeaponDisplayEntity
            {
                WeaponId = created[index].WeaponId,
                Value = created[index].Entity
            });
        }

        entityManager.SetComponentData(pending.RemoteEntity, new NetworkRemoteWeaponDisplay
        {
            Signature = pending.Signature,
            WeaponId = pending.WeaponId,
            WeaponEntity = created.Length == 0 ? Entity.Null : created[0].Entity
        });
    }

    private static void CreateWeaponDisplays(EntityManager entityManager, Entity owner,
        FixedString64Bytes weaponId, PlayerWeaponOption option, NativeList<CreatedDisplay> created)
    {
        // 直线武器的 BulletPrefab 只在收到开火事件时生成，不能在玩家面前创建常驻假子弹。
        if (option.Type == PlayerWeaponOptionType.Straight) return;

        var count = option.Type == PlayerWeaponOptionType.Circle
            ? math.max(1, option.OrbitCount)
            : 1;
        for (var slot = 0; slot < count; slot++)
        {
            var displayEntity = entityManager.Instantiate(option.BulletPrefab);
            ConfigureDisplayEntity(entityManager, displayEntity, owner, option, slot, count);
            AddToLinkedGroup(entityManager, owner, displayEntity);
            created.Add(new CreatedDisplay { WeaponId = weaponId, Entity = displayEntity });
        }
    }

    private static void ApplyRuntimeValue(ref PlayerWeaponOption option, NetworkRoomWeapon weapon)
    {
        option.Cooldown = weapon.Cooldown;
        option.DetectionSize = new float3(weapon.DetectionSize);
        option.MoveSpeed = weapon.BulletMoveSpeed;
        option.AttackDamage = weapon.AttackDamage;
        option.RotationSpeed = weapon.RotationSpeed;
        option.OrbitDistance = weapon.OrbitDistance;
        option.OrbitCount = weapon.OrbitCount;
        option.AttackRange = weapon.AttackRange;
    }

    /// <summary>
    /// 清理上一次显示的所有实体。旧版本只保存一个实体，仍保留参数用于兼容旧世界数据。
    /// </summary>
    private static void DestroyPreviousDisplay(EntityManager entityManager, Entity owner, Entity previous)
    {
        using var oldEntities = new NativeList<Entity>(Allocator.Temp);
        if (entityManager.HasBuffer<NetworkRemoteWeaponDisplayEntity>(owner))
        {
            var entities = entityManager.GetBuffer<NetworkRemoteWeaponDisplayEntity>(owner);
            for (var index = 0; index < entities.Length; index++)
            {
                if (!ContainsEntity(oldEntities, entities[index].Value))
                {
                    oldEntities.Add(entities[index].Value);
                }
            }
        }

        if (previous != Entity.Null && !ContainsEntity(oldEntities, previous))
        {
            oldEntities.Add(previous);
        }

        for (var index = 0; index < oldEntities.Length; index++)
        {
            var displayEntity = oldEntities[index];
            if (!NetworkWeaponEcsUtility.Exists(entityManager, displayEntity))
            {
                continue;
            }

            RemoveFromLinkedGroup(entityManager, owner, displayEntity);
            entityManager.DestroyEntity(displayEntity);
        }

        if (entityManager.HasBuffer<NetworkRemoteWeaponDisplayEntity>(owner))
        {
            entityManager.GetBuffer<NetworkRemoteWeaponDisplayEntity>(owner).Clear();
        }
    }

    /// <summary>
    /// 环绕武器使用网络专用状态更新位置；领域武器通过 Parent 跟随远端玩家。
    /// 所有远端武器都移除物理和攻击数据，因此只承担显示职责。
    /// </summary>
    private static void ConfigureDisplayEntity(
        EntityManager entityManager,
        Entity displayEntity,
        Entity owner,
        PlayerWeaponOption option,
        int slot,
        int count)
    {
        RemoveDisplayComponents(entityManager, displayEntity);

        if (option.Type == PlayerWeaponOptionType.Circle)
        {
            var angle = count <= 0 ? 0f : math.TAU * slot / count;
            var display = new NetworkRemoteCircleWeaponDisplay
            {
                Owner = owner,
                RotationSpeed = option.RotationSpeed,
                OrbitDistance = option.OrbitDistance,
                Angle = angle,
            };
            NetworkWeaponEcsUtility.SetOrAdd(entityManager, displayEntity, display);

            // 网络环绕系统写入世界坐标，因此不能再给环绕物设置 Parent。
            SetTransform(entityManager, displayEntity, GetCircleWorldPosition(entityManager, owner, option, angle));
            entityManager.SetName(displayEntity, "Weapon_Remote_Circle_Display");
            return;
        }

        NetworkWeaponEcsUtility.Remove<NetworkRemoteCircleWeaponDisplay>(entityManager, displayEntity);

        NetworkWeaponEcsUtility.SetOrAdd(entityManager, displayEntity, new Parent { Value = owner });

        var localPosition = GetLocalPosition(option.Type);
        var scale = option.Type == PlayerWeaponOptionType.Area
            ? math.max(0f, option.AttackRange)
            : -1f;
        SetTransform(entityManager, displayEntity, localPosition, scale);
        entityManager.SetName(displayEntity, "Weapon_Remote_Display");
    }

    private static float3 GetCircleWorldPosition(
        EntityManager entityManager,
        Entity owner,
        PlayerWeaponOption option,
        float angle)
    {
        var ownerPosition = entityManager.HasComponent<LocalTransform>(owner)
            ? entityManager.GetComponentData<LocalTransform>(owner).Position
            : float3.zero;
        return ownerPosition + new float3(
            math.cos(angle) * math.max(0f, option.OrbitDistance),
            0.7f,
            math.sin(angle) * math.max(0f, option.OrbitDistance));
    }

    private static float3 GetLocalPosition(PlayerWeaponOptionType type)
    {
        return type switch
        {
            // 与单机 AreaBulletWeaponSystem 保持一致：玩家中心下移 0.5，
            // 预制体的扁平材质/轻微抬高设置由烘焙后的 Transform 保留。
            PlayerWeaponOptionType.Area => new float3(0f, -0.5f, 0f),
            _ => new float3(0.45f, 0.7f, 0.45f),
        };
    }

    private static void SetTransform(EntityManager entityManager, Entity entity, float3 position,
        float scale = -1f)
    {
        if (!entityManager.HasComponent<LocalTransform>(entity))
        {
            return;
        }

        var transform = entityManager.GetComponentData<LocalTransform>(entity);
        transform.Position = position;
        transform.Rotation = quaternion.identity;
        if (scale >= 0f)
        {
            transform.Scale = scale;
        }
        entityManager.SetComponentData(entity, transform);
    }

    private static bool HasValidDisplayEntities(EntityManager entityManager,
        bool hasBuffer, DynamicBuffer<NetworkRemoteWeaponDisplayEntity> entities, Entity fallback)
    {
        if (hasBuffer && entities.Length > 0)
        {
            for (var index = 0; index < entities.Length; index++)
            {
                if (!NetworkWeaponEcsUtility.Exists(entityManager, entities[index].Value))
                {
                    return false;
                }
            }

            return true;
        }

        return NetworkWeaponEcsUtility.Exists(entityManager, fallback);
    }

    private static bool IsRuntimeDisplayCurrent(EntityManager entityManager, Entity owner,
        PlayerWeaponOption option)
    {
        if (option.Type == PlayerWeaponOptionType.Straight)
        {
            return true;
        }

        if (!entityManager.HasBuffer<NetworkRemoteWeaponDisplayEntity>(owner))
        {
            return false;
        }

        var entities = entityManager.GetBuffer<NetworkRemoteWeaponDisplayEntity>(owner);
        var expectedCount = option.Type == PlayerWeaponOptionType.Circle
            ? math.max(1, option.OrbitCount)
            : 1;
        if (entities.Length != expectedCount)
        {
            return false;
        }

        if (option.Type == PlayerWeaponOptionType.Circle)
        {
            for (var index = 0; index < entities.Length; index++)
            {
                var entity = entities[index].Value;
                if (!entityManager.Exists(entity) ||
                    !entityManager.HasComponent<NetworkRemoteCircleWeaponDisplay>(entity))
                {
                    return false;
                }

                var display = entityManager.GetComponentData<NetworkRemoteCircleWeaponDisplay>(entity);
                if (math.abs(display.RotationSpeed - option.RotationSpeed) > 0.001f ||
                    math.abs(display.OrbitDistance - option.OrbitDistance) > 0.001f)
                {
                    return false;
                }
            }
        }
        else
        {
            var entity = entities[0].Value;
            if (!entityManager.Exists(entity) || !entityManager.HasComponent<LocalTransform>(entity))
            {
                return false;
            }

            if (math.abs(entityManager.GetComponentData<LocalTransform>(entity).Scale - option.AttackRange) > 0.001f)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsEntity(NativeList<Entity> entities, Entity target)
    {
        for (var index = 0; index < entities.Length; index++)
        {
            if (entities[index] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetWeaponId(DynamicBuffer<NetworkRoomMember> members, long roomPlayerId,
        out FixedString64Bytes weaponId)
    {
        for (var index = 0; index < members.Length; index++)
        {
            var member = members[index];
            if (member.RoomPlayerId == roomPlayerId && !member.WeaponId.IsEmpty)
            {
                weaponId = member.WeaponId;
                return true;
            }
        }

        weaponId = default;
        return false;
    }

    /// <summary>从本帧复制的成员快照中读取初始武器，避免在结构变化期间持有 ECS Buffer。</summary>
    private static bool TryGetWeaponId(NativeList<NetworkRoomMember> members, long roomPlayerId,
        out FixedString64Bytes weaponId)
    {
        for (var index = 0; index < members.Length; index++)
        {
            var member = members[index];
            if (member.RoomPlayerId == roomPlayerId && !member.WeaponId.IsEmpty)
            {
                weaponId = member.WeaponId;
                return true;
            }
        }

        weaponId = default;
        return false;
    }

    private static void ApplyRuntime(DynamicBuffer<NetworkRoomWeapon> weapons, long roomPlayerId,
        ref PlayerWeaponOption option)
    {
        for (var index = 0; index < weapons.Length; index++)
        {
            var weapon = weapons[index];
            if (weapon.RoomPlayerId != roomPlayerId || weapon.WeaponId != option.WeaponId)
            {
                continue;
            }

            option.Cooldown = weapon.Cooldown;
            option.DetectionSize = new Unity.Mathematics.float3(weapon.DetectionSize);
            option.MoveSpeed = weapon.BulletMoveSpeed;
            option.AttackDamage = weapon.AttackDamage;
            option.RotationSpeed = weapon.RotationSpeed;
            option.OrbitDistance = weapon.OrbitDistance;
            option.OrbitCount = weapon.OrbitCount;
            option.AttackRange = weapon.AttackRange;
            return;
        }
    }

    private static bool TryFindWeapon(DynamicBuffer<PlayerWeaponOption> options,
        FixedString64Bytes weaponId, out PlayerWeaponOption option)
    {
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].WeaponId == weaponId)
            {
                option = options[index];
                return true;
            }
        }

        option = default;
        return false;
    }

    /// <summary>从本帧复制的武器配置中查找预制体和显示类型。</summary>
    private static bool TryFindWeapon(NativeList<PlayerWeaponOption> options,
        FixedString64Bytes weaponId, out PlayerWeaponOption option)
    {
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].WeaponId == weaponId)
            {
                option = options[index];
                return true;
            }
        }

        option = default;
        return false;
    }

    /// <summary>
    /// 判断远端玩家是否拥有需要常驻显示实体的武器。
    /// 直线武器只在开火事件到达时生成飞行子弹，没有常驻实体是正常状态。
    /// </summary>
    private static bool HasResidentWeapon(
        NativeList<NetworkRoomMember> members,
        NativeList<NetworkRoomWeapon> weapons,
        NativeList<PlayerWeaponOption> options,
        long roomPlayerId)
    {
        var foundRuntime = false;
        for (var index = 0; index < weapons.Length; index++)
        {
            var weapon = weapons[index];
            if (weapon.RoomPlayerId != roomPlayerId) continue;
            foundRuntime = true;
            if (TryFindWeapon(options, weapon.WeaponId, out var option) &&
                option.Type != PlayerWeaponOptionType.Straight)
            {
                return true;
            }
        }

        if (foundRuntime)
        {
            return false;
        }

        return TryGetWeaponId(members, roomPlayerId, out var initialId) &&
               TryFindWeapon(options, initialId, out var initialOption) &&
               initialOption.Type != PlayerWeaponOptionType.Straight;
    }

    private static void RemoveDisplayComponents(EntityManager entityManager, Entity entity)
    {
        NetworkWeaponEcsUtility.Remove<StraightBulletData>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<AreaBulletData>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<CircleBulletData>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<CircleBulletOrbit>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<DestroyEntityFlag>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<PhysicsCollider>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<PhysicsMass>(entityManager, entity);
        NetworkWeaponEcsUtility.Remove<PhysicsVelocity>(entityManager, entity);
    }

    private static void AddToLinkedGroup(EntityManager entityManager, Entity owner, Entity display)
    {
        if (entityManager.HasBuffer<LinkedEntityGroup>(owner))
        {
            entityManager.GetBuffer<LinkedEntityGroup>(owner).Add(new LinkedEntityGroup { Value = display });
            return;
        }

        var links = entityManager.AddBuffer<LinkedEntityGroup>(owner);
        links.Add(new LinkedEntityGroup { Value = owner });
        links.Add(new LinkedEntityGroup { Value = display });
    }

    private static void RemoveFromLinkedGroup(EntityManager entityManager, Entity owner, Entity display)
    {
        if (!entityManager.HasBuffer<LinkedEntityGroup>(owner))
        {
            return;
        }

        var links = entityManager.GetBuffer<LinkedEntityGroup>(owner);
        for (var index = links.Length - 1; index >= 0; index--)
        {
            if (links[index].Value == display)
            {
                links.RemoveAt(index);
            }
        }
    }
}

/// <summary>
/// 远端环绕武器自己的运行时状态。
/// 它不复用 CircleBulletOrbit，因为 CircleBulletOrbit 的公共系统需要
/// 拥有者带有 CircleBulletWeapon，而远端玩家只负责显示，不应带本地攻击组件。
/// </summary>
public struct NetworkRemoteCircleWeaponDisplay : IComponentData
{
    public Entity Owner;
    public float RotationSpeed;
    public float OrbitDistance;
    public float Angle;
}

/// <summary>
/// 只更新远端环绕武器的视觉位置和旋转，不参与碰撞、伤害或本地攻击。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(NetworkRemotePlayerPositionSyncSystem))]
public partial struct NetworkRemoteCircleWeaponDisplaySystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        var entityManager = state.EntityManager;

        foreach (var (transform, display) in
                 SystemAPI.Query<RefRW<LocalTransform>, RefRW<NetworkRemoteCircleWeaponDisplay>>())
        {
            var owner = display.ValueRO.Owner;
            if (owner == Entity.Null ||
                !entityManager.Exists(owner) ||
                !entityManager.HasComponent<LocalTransform>(owner))
            {
                continue;
            }

            var ownerTransform = entityManager.GetComponentData<LocalTransform>(owner);
            ref var value = ref display.ValueRW;
            value.Angle = math.fmod(
                value.Angle + math.radians(value.RotationSpeed) * deltaTime,
                math.TAU);
            if (value.Angle < 0f)
            {
                value.Angle += math.TAU;
            }

            var distance = math.max(0f, value.OrbitDistance);
            transform.ValueRW.Position = ownerTransform.Position + new float3(
                math.cos(value.Angle) * distance,
                0f,
                math.sin(value.Angle) * distance);
            transform.ValueRW.Rotation = quaternion.RotateY(-value.Angle);
        }
    }
}
#endif
