#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 将 Fantasy 网络管理器的主线程状态复制为 Unity ECS 单例数据。
/// Session 只留在 FantasyNetworkManager 中，Burst Job 永远不接触它。
/// </summary>
public sealed class FantasyNetworkEcsBridge : MonoBehaviour
{
    [FormerlySerializedAs("connectionTest")]
    [SerializeField] private FantasyNetworkManager network;

    private World world;
    // 所有网络快照组件和 Buffer 共用一个 ECS 数据实体。
    // 它不是服务端 Entity，也不代表玩家本体，只是网络层到 ECS 的数据容器。
    private Entity networkStateEntity;
    private readonly List<NetworkLocalInputSample> pendingLocalInputs = new();
    private readonly List<NetworkWeaponFireSnapshot> pendingWeaponFires = new();
    private readonly List<NetworkLootPickedSnapshot> pendingLootPicked = new();
    // 以下签名只用于节流日志或避免重复复制同一份位置快照，不参与游戏规则。
    // 使用 long.MinValue 表示“本轮 Play Mode 尚未发布过”。
    private NetworkConnectionStatus? lastLoggedConnectionStatus;
    private long lastLoggedIdentitySignature = long.MinValue;
    private long lastLoggedMembersSignature = long.MinValue;
    private long lastCopiedMembersVersion = long.MinValue;
    private long lastCopiedMembersRoomId = long.MinValue;
    private long lastCopiedMembersPlayerId = long.MinValue;
    // 位置复制会影响实际同步，因此这里不用哈希，避免碰撞导致跳过一份快照。
    private long lastCopiedPositionRoomId = long.MinValue;
    private long lastCopiedPositionServerTick = long.MinValue;
    private bool lastCopiedPositionValid;
    private long lastCopiedEnemyRoomId = long.MinValue;
    private long lastCopiedEnemyServerTick = long.MinValue;
    private bool lastCopiedEnemyValid;
    private long lastCopiedLootRoomId = long.MinValue;
    private long lastCopiedLootServerTick = long.MinValue;
    private long lastWeaponFireRoomId = long.MinValue;

    /// <summary>
    /// 在 Unity 生命周期开始时获取同一对象上的连接脚本。
    /// Bridge 只依赖它公开的状态属性，不取得或保存其中的 Session。
    /// </summary>
    private void Awake()
    {
        network ??= FantasyNetworkManager.Instance;
        network ??= GetComponent<FantasyNetworkManager>();
    }

    /// <summary>
    /// 每个渲染帧在主线程把网络层的最新状态复制到 ECS 单例。
    /// 这里允许使用 EntityManager 做结构变化；Burst Job 不会执行此方法。
    /// </summary>
    private void Update()
    {
        if (!TryGetEntityManager(out var entityManager))
        {
            return;
        }

        if (networkStateEntity == Entity.Null || !entityManager.Exists(networkStateEntity))
        {
            ResetPublishSignatures();
            networkStateEntity = entityManager.CreateEntity(
                typeof(NetworkConnectionState),
                typeof(NetworkPlayerIdentity),
                typeof(NetworkRoomMembersState),
                typeof(NetworkPlayerPositionState),
                typeof(NetworkLocalPlayerPredictionState),
                typeof(NetworkEnemySnapshotState),
                typeof(NetworkWaveState),
                typeof(NetworkLootSnapshotState));
            entityManager.AddBuffer<NetworkRoomMember>(networkStateEntity);
            entityManager.AddBuffer<NetworkRoomWeapon>(networkStateEntity);
            entityManager.AddBuffer<NetworkPlayerPosition>(networkStateEntity);
            entityManager.AddBuffer<NetworkLocalInput>(networkStateEntity);
            entityManager.AddBuffer<NetworkEnemyState>(networkStateEntity);
            entityManager.AddBuffer<NetworkEnemyKilledState>(networkStateEntity);
            entityManager.AddBuffer<NetworkEnemyPathNodeState>(networkStateEntity);
            entityManager.AddBuffer<NetworkEnemyProjectileState>(networkStateEntity);
            entityManager.AddBuffer<NetworkRemoteWeaponFire>(networkStateEntity);
            entityManager.AddBuffer<NetworkLootDrop>(networkStateEntity);
            entityManager.AddBuffer<NetworkLootPickedEvent>(networkStateEntity);
        }
        else if (!entityManager.HasBuffer<NetworkLootPickedEvent>(networkStateEntity))
        {
            // 兼容已经存在的旧 ECS World；新增协议事件 Buffer 需要补到旧状态实体上。
            entityManager.AddBuffer<NetworkLootPickedEvent>(networkStateEntity);
        }

        if (!entityManager.HasBuffer<NetworkEnemyPathNodeState>(networkStateEntity))
        {
            // 兼容脚本重载后仍存在的旧状态实体。
            entityManager.AddBuffer<NetworkEnemyPathNodeState>(networkStateEntity);
        }

        if (!entityManager.HasBuffer<NetworkEnemyKilledState>(networkStateEntity))
        {
            entityManager.AddBuffer<NetworkEnemyKilledState>(networkStateEntity);
        }

        //获取现在的链接状态
        var status = GetConnectionStatus();
        //写入实体
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkConnectionState
            {
                Status = status,
                RemotePort = network != null ? network.RemotePort : 0
            });

        var roomId = network != null ? network.RoomId : 0;
        var roomPlayerId = network != null ? network.RoomPlayerId : 0;
        var isIdentityValid = roomId != 0 && roomPlayerId != 0;
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkPlayerIdentity
            {
                RoomId = roomId,
                RoomPlayerId = roomPlayerId,
                IsValid = isIdentityValid
            });

        // RoomMembers 是网络管理器保存的 C# 快照；这里把它复制成 ECS 可读取的纯数据。
        var roomMembers = network?.RoomMembers;
        var memberCount = roomMembers?.Count ?? 0;
        var isRoomMembersValid = roomId != 0 && memberCount > 0;
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkRoomMembersState
            {
                RoomId = roomId,
                MemberCount = memberCount,
                IsValid = isRoomMembersValid
            });

        var membersVersion = network?.MembersVersion ?? 0;
        if (lastCopiedMembersVersion != membersVersion || lastCopiedMembersRoomId != roomId ||
            lastCopiedMembersPlayerId != roomPlayerId)
        {
            // 每次同步先清空旧名单，再写入服务端最新名单，避免成员离开后残留旧元素。
            var memberBuffer = entityManager.GetBuffer<NetworkRoomMember>(networkStateEntity);
            var weaponBuffer = entityManager.GetBuffer<NetworkRoomWeapon>(networkStateEntity);
            memberBuffer.Clear();
            weaponBuffer.Clear();
            var membersHash = roomId;
            if (roomMembers != null)
            {
                foreach (var member in roomMembers)
                {
                    // IsLocal 是客户端自己的视角：只有 ID 等于当前客户端身份的成员才是 Local。
                    var isLocal = member.RoomPlayerId != 0 && member.RoomPlayerId == roomPlayerId;
                    memberBuffer.Add(new NetworkRoomMember
                    {
                        RoomPlayerId = member.RoomPlayerId,
                        IsReady = member.IsReady,
                        IsOwner = member.IsOwner,
                        IsLocal = isLocal,
                        // FixedString 是 ECS 可安全存储的定长字符串；网络层 string 先在主线程完成转换。
                        CharacterId = new Unity.Collections.FixedString64Bytes(member.CharacterId ?? string.Empty),
                        WeaponId = new Unity.Collections.FixedString64Bytes(member.WeaponId ?? string.Empty),
                        IsLoadoutReady = member.IsLoadoutReady,
                        UserName = new Unity.Collections.FixedString64Bytes(member.UserName ?? string.Empty)
                    });

                    foreach (var weapon in member.Weapons)
                    {
                        weaponBuffer.Add(new NetworkRoomWeapon
                        {
                            RoomPlayerId = member.RoomPlayerId,
                            WeaponId = new Unity.Collections.FixedString64Bytes(weapon.WeaponId),
                            Level = weapon.Level,
                            AttackDamage = weapon.AttackDamage,
                            Cooldown = weapon.Cooldown,
                            DetectionSize = weapon.DetectionSize,
                            BulletMoveSpeed = weapon.BulletMoveSpeed,
                            RotationSpeed = weapon.RotationSpeed,
                            OrbitDistance = weapon.OrbitDistance,
                            OrbitCount = weapon.OrbitCount,
                            AttackRange = weapon.AttackRange
                        });
                    }

                    // 用简单哈希判断快照是否变化，只用于减少日志，不参与身份安全或业务判断。
                    membersHash = unchecked(membersHash * 31 + member.RoomPlayerId);
                    membersHash = unchecked(membersHash * 31 + (member.IsReady ? 1 : 0));
                    membersHash = unchecked(membersHash * 31 + (member.IsOwner ? 1 : 0));
                    membersHash = unchecked(membersHash * 31 + member.CharacterId.GetHashCode());
                    membersHash = unchecked(membersHash * 31 + member.WeaponId.GetHashCode());
                    membersHash = unchecked(membersHash * 31 + (member.IsLoadoutReady ? 1 : 0));
                    membersHash = unchecked(membersHash * 31 + member.UserName.GetHashCode());
                }
            }

            if (lastLoggedMembersSignature != membersHash)
            {
                lastLoggedMembersSignature = membersHash;
                var memberSummary = string.Empty;
                if (roomMembers != null)
                {
                    foreach (var member in roomMembers)
                    {
                        var role = member.RoomPlayerId == roomPlayerId ? "Local" : "Remote";
                        memberSummary += $"[{role} RoomPlayerId={member.RoomPlayerId}, Character={member.CharacterId}, Weapon={member.WeaponId}, LoadoutReady={member.IsLoadoutReady}] ";
                    }
                }

                Debug.Log(
                    $"[FantasyNetEcs] ECS 房间成员已更新: Valid={isRoomMembersValid}, " +
                    $"RoomId={roomId}, Members={memberCount}, {memberSummary}");
            }

            lastCopiedMembersVersion = membersVersion;
            lastCopiedMembersRoomId = roomId;
            lastCopiedMembersPlayerId = roomPlayerId;
        }

        // PlayerPositions 是网络管理器保存的 C# 快照；复制后 ECS 系统只处理
        // NetworkPlayerPosition 纯值，而不会接触 Fantasy 的 Session 或对象池消息。
        var playerPositions = network?.PlayerPositions;
        var serverTick = network?.ServerTick ?? 0;
        var playerPositionCount = playerPositions?.Count ?? 0;
        var isPlayerPositionValid = roomId != 0 && serverTick > 0 && playerPositionCount > 0;
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkPlayerPositionState
            {
                RoomId = roomId,
                ServerTick = serverTick,
                IsValid = isPlayerPositionValid
            });

        // 只有服务端 Tick、房间或有效性变化时才重建 Buffer。
        // 同一个快照在多个渲染帧之间被 ECS 重复读取是预期行为，不需要每帧重复复制。
        if (lastCopiedPositionRoomId != roomId ||
            lastCopiedPositionServerTick != serverTick ||
            lastCopiedPositionValid != isPlayerPositionValid)
        {
            var positionBuffer = entityManager.GetBuffer<NetworkPlayerPosition>(networkStateEntity);
            positionBuffer.Clear();

            if (playerPositions != null)
            {
                foreach (var playerPosition in playerPositions)
                {
                    if (playerPosition == null || playerPosition.RoomPlayerId == 0)
                    {
                        continue;
                    }

                    positionBuffer.Add(new NetworkPlayerPosition
                    {
                        RoomPlayerId = playerPosition.RoomPlayerId,
                        Position = new Unity.Mathematics.float3(
                            playerPosition.PositionX,
                            playerPosition.PositionY,
                            playerPosition.PositionZ),
                        LastProcessedInputTick = playerPosition.LastProcessedInputTick,
                        MaxHp = playerPosition.MaxHp,
                        CurrentHp = playerPosition.CurrentHp,
                        IsDead = playerPosition.IsDead,
                        RespawnTicksRemaining = playerPosition.RespawnTicksRemaining,
                        Gold = playerPosition.Gold,
                        Experience = playerPosition.Experience,
                        PendingUpgradeSelections = playerPosition.PendingUpgradeSelections,
                        Level = playerPosition.Level,
                        NextLevelExperience = playerPosition.NextLevelExperience,
                        PickupRange = playerPosition.PickupRange,
                        PickupSpeed = playerPosition.PickupSpeed,
                        MoveSpeed = playerPosition.MoveSpeed
                    });
                }
            }

            lastCopiedPositionRoomId = roomId;
            lastCopiedPositionServerTick = serverTick;
            lastCopiedPositionValid = isPlayerPositionValid;
        }

        // 只在敌人快照变化时复制，避免每个渲染帧重复重建同一份 ECS Buffer。
        var networkEnemies = network?.Enemies;
        var enemyServerTick = network?.EnemyServerTick ?? 0;
        var enemyCount = networkEnemies?.Count ?? 0;
        var isEnemySnapshotValid = roomId != 0 && enemyServerTick > 0;
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkEnemySnapshotState
            {
                RoomId = roomId,
                ServerTick = enemyServerTick,
                IsValid = isEnemySnapshotValid
            });

        if (lastCopiedEnemyRoomId != roomId ||
            lastCopiedEnemyServerTick != enemyServerTick ||
            lastCopiedEnemyValid != isEnemySnapshotValid)
        {
            if (!entityManager.HasBuffer<NetworkEnemyProjectileState>(networkStateEntity))
            {
                entityManager.AddBuffer<NetworkEnemyProjectileState>(networkStateEntity);
            }

            var enemyBuffer = entityManager.GetBuffer<NetworkEnemyState>(networkStateEntity);
            var killedBuffer = entityManager.GetBuffer<NetworkEnemyKilledState>(networkStateEntity);
            var pathBuffer = entityManager.GetBuffer<NetworkEnemyPathNodeState>(networkStateEntity);
            var projectileBuffer = entityManager.GetBuffer<NetworkEnemyProjectileState>(networkStateEntity);
            enemyBuffer.Clear();
            killedBuffer.Clear();
            pathBuffer.Clear();
            projectileBuffer.Clear();

            if (networkEnemies != null)
            {
                foreach (var enemy in networkEnemies)
                {
                    if (enemy == null || enemy.EnemyId == 0)
                    {
                        continue;
                    }

                    enemyBuffer.Add(new NetworkEnemyState
                    {
                        EnemyId = enemy.EnemyId,
                        EnemyType = enemy.EnemyType,
                        Position = new Unity.Mathematics.float3(
                            enemy.PositionX,
                            enemy.PositionY,
                            enemy.PositionZ),
                        RotationY = enemy.RotationY,
                        MaxHp = enemy.MaxHp,
                        CurrentHp = enemy.CurrentHp
                    });

                    foreach (var node in enemy.Path)
                    {
                        pathBuffer.Add(new NetworkEnemyPathNodeState
                        {
                            EnemyId = enemy.EnemyId,
                            Position = new Unity.Mathematics.float3(node.PositionX, node.PositionY, node.PositionZ)
                        });
                    }
                }
            }

            var killedEnemyIds = network?.KilledEnemyIds;
            if (killedEnemyIds != null)
            {
                foreach (var enemyId in killedEnemyIds)
                {
                    killedBuffer.Add(new NetworkEnemyKilledState { EnemyId = enemyId });
                }
            }

            var projectiles = network?.EnemyProjectiles;
            if (projectiles != null)
            {
                foreach (var projectile in projectiles)
                {
                    projectileBuffer.Add(new NetworkEnemyProjectileState
                    {
                        ProjectileId = projectile.ProjectileId,
                        SourceEnemyId = projectile.SourceEnemyId,
                        Position = new Unity.Mathematics.float3(
                            projectile.PositionX,
                            projectile.PositionY,
                            projectile.PositionZ),
                        Velocity = new Unity.Mathematics.float3(
                            projectile.VelocityX,
                            0f,
                            projectile.VelocityZ)
                    });
                }
            }

            lastCopiedEnemyRoomId = roomId;
            lastCopiedEnemyServerTick = enemyServerTick;
            lastCopiedEnemyValid = isEnemySnapshotValid;
        }

        // 掉落快照也是完整列表：服务端删除一枚掉落后，客户端清空并重建即可同步移除。
        var lootSnapshot = network?.Loot;
        var lootTick = network?.LootServerTick ?? 0;
        var lootValid = roomId != 0 && lootTick > 0;
        var lootRoomChanged = lastCopiedLootRoomId != roomId;
        entityManager.SetComponentData(networkStateEntity, new NetworkLootSnapshotState
        {
            RoomId = lootValid ? roomId : 0,
            ServerTick = lootValid ? lootTick : 0,
            IsValid = lootValid
        });
        if (lootRoomChanged || lastCopiedLootServerTick != lootTick)
        {
            var lootBuffer = entityManager.GetBuffer<NetworkLootDrop>(networkStateEntity);
            lootBuffer.Clear();
            if (lootSnapshot != null)
            {
                foreach (var drop in lootSnapshot)
                {
                    lootBuffer.Add(new NetworkLootDrop
                    {
                        DropId = drop.DropId,
                        Type = drop.Type,
                        Position = new Unity.Mathematics.float3(drop.PositionX, drop.PositionY, drop.PositionZ),
                        Value = drop.Value,
                        AttractedRoomPlayerId = drop.AttractedRoomPlayerId
                    });
                }
            }
            lastCopiedLootRoomId = roomId;
            lastCopiedLootServerTick = lootTick;
        }

        var pickedBuffer = entityManager.GetBuffer<NetworkLootPickedEvent>(networkStateEntity);
        if (lootRoomChanged)
        {
            // 切换房间或断线重连时，上一房间尚未消费的拾取事件不能进入新房间。
            pickedBuffer.Clear();
        }

        network?.CopyLootPicked(pendingLootPicked);
        if (pendingLootPicked.Count > 0)
        {
            foreach (var picked in pendingLootPicked)
            {
                pickedBuffer.Add(new NetworkLootPickedEvent
                {
                    DropId = picked.DropId,
                    RoomPlayerId = picked.RoomPlayerId
                });
            }
        }

        // Wave 是低频服务端权威状态。一份最新快照就完整描述当前波次，因此不需要 Buffer。
        var wave = network?.Wave;
        var isWaveValid = wave != null && wave.RoomId == roomId && roomId != 0;
        entityManager.SetComponentData(
            networkStateEntity,
            new NetworkWaveState
            {
                RoomId = isWaveValid ? wave.RoomId : 0,
                ServerTick = isWaveValid ? wave.ServerTick : 0,
                WaveState = isWaveValid ? wave.WaveState : 0,
                CurrentWaveNumber = isWaveValid ? wave.CurrentWaveNumber : 0,
                RemainingEnemies = isWaveValid ? wave.RemainingEnemies : 0,
                RemainingSeconds = isWaveValid ? wave.RemainingSeconds : 0,
                IsWaveEnded = isWaveValid && wave.IsWaveEnded,
                HasBoss = isWaveValid && wave.HasBoss,
                IsValid = isWaveValid
            });

        // 开火事件是一次性数据，不能像位置快照一样每帧清空后只保留最后一份。
        // 先追加到 ECS Buffer，远端子弹系统成功创建视觉实体后再移除对应元素。
        if (!entityManager.HasBuffer<NetworkRemoteWeaponFire>(networkStateEntity))
        {
            entityManager.AddBuffer<NetworkRemoteWeaponFire>(networkStateEntity);
        }

        var weaponFireBuffer = entityManager.GetBuffer<NetworkRemoteWeaponFire>(networkStateEntity);
        if (lastWeaponFireRoomId != roomId)
        {
            weaponFireBuffer.Clear();
            lastWeaponFireRoomId = roomId;
        }

        pendingWeaponFires.Clear();
        network?.CopyWeaponFires(pendingWeaponFires);
        foreach (var fire in pendingWeaponFires)
        {
            weaponFireBuffer.Add(new NetworkRemoteWeaponFire
            {
                RoomPlayerId = fire.RoomPlayerId,
                WeaponId = new Unity.Collections.FixedString64Bytes(fire.WeaponId),
                Position = new Unity.Mathematics.float3(fire.PositionX, fire.PositionY, fire.PositionZ),
                Direction = new Unity.Mathematics.float2(fire.DirectionX, fire.DirectionZ)
            });
        }

        // 将网络管理器里的未确认输入复制到 ECS。这里复制的是数值，不把 Queue 或 Session 放入 ECS。
        var predictionState = entityManager.GetComponentData<NetworkLocalPlayerPredictionState>(networkStateEntity);
        // ServerTick 只在当前房间内有意义。换房、断线后重新入房或重新开始对局时，
        // 新房间的 Tick 通常会从较小的数字重新开始；必须清掉旧房间的游标，
        // 否则预测系统会误以为新快照已经处理过。
        if (predictionState.RoomId != roomId)
        {
            predictionState.LastAppliedServerTick = -1;
            predictionState.NextDiagnosticTime = 0d;
        }

        predictionState.RoomId = roomId;
        predictionState.ServerTick = serverTick;
        predictionState.LastConfirmedInputTick = network?.ConfirmedInputTick ?? -1;
        predictionState.IsValid = isIdentityValid && isPlayerPositionValid;
        entityManager.SetComponentData(networkStateEntity, predictionState);

        var localInputBuffer = entityManager.GetBuffer<NetworkLocalInput>(networkStateEntity);
        localInputBuffer.Clear();
        pendingLocalInputs.Clear();
        network?.CopyPendingInputs(pendingLocalInputs);
        //将仍然未确认的输入复制到ECS的Buffer中 供本地预测系统回滚重放
        foreach (var input in pendingLocalInputs)
        {
            localInputBuffer.Add(new NetworkLocalInput
            {
                InputTick = input.InputTick,
                MoveDirection = new Unity.Mathematics.float2(input.MoveX, input.MoveZ)
            });
        }

        if (lastLoggedConnectionStatus != status)
        {
            lastLoggedConnectionStatus = status;
            Debug.Log($"[FantasyNetEcs] ECS 连接状态已更新: {status}");
        }

        var identitySignature = unchecked(roomId * 31 + roomPlayerId);
        identitySignature = unchecked(identitySignature * 31 + (isIdentityValid ? 1 : 0));
        if (lastLoggedIdentitySignature != identitySignature)
        {
            lastLoggedIdentitySignature = identitySignature;
            Debug.Log(
                $"[FantasyNetEcs] ECS 网络身份已更新: Valid={isIdentityValid}, " +
                $"RoomId={roomId}, RoomPlayerId={roomPlayerId}");
        }
    }

    /// <summary>
    /// 将连接脚本的两个布尔状态转换为 ECS 使用的三态枚举。
    /// 连接成功优先级最高，避免回调切换帧把已连接状态误写为 Connecting。
    /// </summary>
    private NetworkConnectionStatus GetConnectionStatus()
    {
        if (network == null || !network.enabled)
        {
            return NetworkConnectionStatus.Disconnected;
        }

        if (network.IsConnected)
        {
            return NetworkConnectionStatus.Connected;
        }

        return network.IsConnecting
            ? NetworkConnectionStatus.Connecting
            : NetworkConnectionStatus.Disconnected;
    }

    /// <summary>
    /// 获取当前默认 ECS World 的 EntityManager。
    /// Play Mode 切换时 World 可能已释放或被重建，因此先重置旧实体引用再继续写入。
    /// </summary>
    private bool TryGetEntityManager(out EntityManager entityManager)
    {
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            networkStateEntity = Entity.Null;
            ResetPublishSignatures();
        }

        if (world == null || !world.IsCreated)
        {
            entityManager = default;
            return false;
        }

        entityManager = world.EntityManager;
        return true;
    }

    /// <summary>
    /// 场景对象销毁时清理本 Bridge 创建的 ECS 状态实体。
    /// 先检查 World 是否仍有效，避免 Unity 先释放 ECS World 后的重复销毁异常。
    /// </summary>
    private void OnDestroy()
    {
        // 这个实体由本 Bridge 创建；场景退出时清理，避免测试状态泄漏到后续场景。
        if (world != null && world.IsCreated &&
            networkStateEntity != Entity.Null &&
            world.EntityManager.Exists(networkStateEntity))
        {
            world.EntityManager.DestroyEntity(networkStateEntity);
        }

        networkStateEntity = Entity.Null;
        ResetPublishSignatures();
    }

    /// <summary>
    /// 清空 Bridge 自己的日志和快照复制游标。
    /// ECS World 被重建后，旧 World 的 Entity 不能与新 World 的状态签名混用。
    /// </summary>
    private void ResetPublishSignatures()
    {
        lastLoggedConnectionStatus = null;
        lastLoggedIdentitySignature = long.MinValue;
        lastLoggedMembersSignature = long.MinValue;
        lastCopiedMembersVersion = long.MinValue;
        lastCopiedMembersRoomId = long.MinValue;
        lastCopiedMembersPlayerId = long.MinValue;
        lastCopiedPositionRoomId = long.MinValue;
        lastCopiedPositionServerTick = long.MinValue;
        lastCopiedPositionValid = false;
        lastCopiedEnemyRoomId = long.MinValue;
        lastCopiedEnemyServerTick = long.MinValue;
        lastCopiedEnemyValid = false;
        lastCopiedLootRoomId = long.MinValue;
        lastCopiedLootServerTick = long.MinValue;
        lastWeaponFireRoomId = long.MinValue;
    }
}
#endif
