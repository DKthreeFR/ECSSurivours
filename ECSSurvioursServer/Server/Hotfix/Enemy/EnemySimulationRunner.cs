using Fantasy.Entitas;
using System.Linq;

namespace Fantasy;

/// <summary>
/// Enemy 模块的服务端生成、移动和快照循环。
/// 当前敌人的位置由服务端计算，客户端只接收快照并显示。
/// </summary>
public static class EnemySimulationRunner
{
    /// <summary>
    /// 初始化一个刚进入 Playing 的房间，并启动 Scene 级敌人循环。
    /// </summary>
    public static void Start(RoomManagerComponent roomManager, Room room)
    {
        //先清理一个房间内已生成的服务端敌人
        ResetRoom(room);

        var state = roomManager.Scene.GetOrAddComponent<EnemySimulationState>();
        //加载导航网格
        NavigationGridStore.Current ??= LoadNavigationGrid();
        if (!state.NavigationModeLogged)
        {
            state.NavigationModeLogged = true;
            Log.Info(EnemyConstants.UseAStar && NavigationGridStore.Current != null
                ? "[Enemy] Navigation mode: AStar"
                : "[Enemy] Navigation mode: Direct");
        }
        if (state.TimerId != 0)
        {
            return;
        }

        // ServerTick 必须在定时器停止后继续递增，不能因为重新开始而回退。
        // 客户端会拒绝比上一份快照更旧的 Tick；保留它才能让新一局状态被正常接受。
        //每固定tick间隔遍历所有房间 检查是否生成怪物
        state.TimerId = roomManager.Scene.TimerComponent.Net.RepeatedTimer(
            EnemyConstants.TickIntervalMilliseconds,
            () => RunTick(roomManager, state));

        Log.Info($"[Enemy] Simulation timer started: IntervalMs={EnemyConstants.TickIntervalMilliseconds}");
    }

    private static NavigationGrid? LoadNavigationGrid()
    {
        // Main 的运行目录会包含由 Main.csproj 复制来的导航文件。
        var path = Path.Combine(AppContext.BaseDirectory, "NavigationGrid.json");
        return NavigationGrid.Load(path);
    }

    /// <summary>
    /// 没有进行中的房间时停止敌人循环，避免客户端全部断开后服务端仍然继续生成和广播。
    /// </summary>
    public static void StopIfNoPlayingRooms(RoomManagerComponent roomManager)
    {
        foreach (var room in roomManager.Rooms.Values)
        {
            if (room.State == Room.PlayingState && room.WaveState == Room.WavePlayingState)
            {
                return;
            }
        }

        var state = roomManager.Scene.GetComponent<EnemySimulationState>();
        if (state == null || state.TimerId == 0)
        {
            return;
        }

        roomManager.Scene.TimerComponent.Net.Remove(ref state.TimerId);
        // EnemySimulationState 属于整个 Scene，而不是某一局或某个房间。
        // 这里只停止定时器，不能 Dispose 状态实体：Dispose 会把它从 Scene 移除并清零
        // ServerTick，下一局重新创建时客户端会把 Tick=0 的 Wave 快照当成旧消息丢弃。
        Log.Info("[Enemy] Simulation timer stopped: no playing rooms remain.");
    }

    /// <summary>清理一个房间中已经生成的服务端敌人。</summary>
    public static void ResetRoom(Room room)
    {
        ClearRoomEnemies(room);
        ClearRoomLoot(room);
        room.EnemyWaveIndex = 0;
        room.RemainingEnemiesToSpawn = EnemyConstants.Waves.Length > 0
            ? EnemyConstants.Waves[0].EnemyCount
            : 0;
        room.RemainingBossesToSpawn = EnemyConstants.Waves.Length > 0
            ? EnemyConstants.Waves[0].BossCount
            : 0;
        room.EnemySpawnTimer = 0f;
        room.EnemyRandomState = (uint)(room.Id == 0 ? 1 : room.Id);
        room.WaveState = Room.WavePlayingState;
        room.EnemyWaveElapsedTime = 0f;
        room.EnemyWaveClearTimer = 0f;
        room.WaveSettlementDelayTimer = 0f;
        room.IsWaveEnded = false;
        room.UpgradePhase = 0;
        room.UpgradeWaveNumber = 0;
        room.ShopPhase = 0;
        room.ShopWaveNumber = 0;
        foreach (var player in room.Members.Values)
        {
            // 金币只在一局对局内有效。正式开始或重新开始时统一发放初始金币，
            // 后续应由掉落物拾取模块增加，而不是在敌人死亡时直接结算。
            player.Gold = RoomPlayer.InitialMatchGold;
            player.Experience = 0f;
            player.Level = 1;
            //重置初始化房间内玩家升级所需要的基础经验值
            player.NextLevelExperience = 130f;
            player.ExperiencePerLevel = 130f;
            // ResetRoom 是每局的统一入口，运行属性也必须在这里恢复，
            // 否则上一局商店购买的加成会被带入新一局。
            player.MoveSpeed = MovementConstants.PlayerMoveSpeed;
            player.PickupRange = 2f;
            player.PickupSpeed = 5f;
            player.Weapons.Clear();
            if (ShopCardCatalog.TryCreateWeapon(player.WeaponId, out var initialWeapon))
            {
                player.Weapons.Add(initialWeapon);
            }
            player.ResetSettlementState();
        }
    }

    /// <summary>释放一个房间中所有服务端敌人与投射物，但保留当前 Wave 进度。</summary>
    public static void ClearRoomEnemies(Room room)
    {
        // 敌人实体清理前先清掉对应的 A* 路径缓存。
        EnemyNavigationSimulation.Clear(room);
        foreach (var enemy in room.Enemies.Values)
        {
            enemy.Dispose();
        }

        foreach (var projectile in room.EnemyProjectiles.Values)
        {
            projectile.Dispose();
        }

        room.Enemies.Clear();
        room.EnemyProjectiles.Clear();
    }

    /// <summary>释放房间中尚未拾取的掉落物。</summary>
    public static void ClearRoomLoot(Room room)
    {
        foreach (var drop in room.LootDrops.Values)
        {
            drop.Dispose();
        }

        room.LootDrops.Clear();
    }

    private static void RunTick(RoomManagerComponent roomManager, EnemySimulationState state)
    {
        state.ServerTick++;

        foreach (var room in roomManager.Rooms.Values)
        {
            if (room.State != Room.PlayingState)
            {
                continue;
            }

            // Wave 先决定本 Tick 是否已经结束对局；仍在进行时 Enemy 模块再移动和攻击。
            // 敌人生成由 Wave 模块触发，避免 Enemy 模块同时承担“何时切波”的职责。
            if (room.WaveState == Room.WavePlayingState)
            {
                MoveEnemies(room);
                EnemyAttackSimulation.Run(room, state.ServerTick * EnemyConstants.TickIntervalSeconds);
                WaveSimulationRunner.RunTick(room);
            }

            // 即使对局刚结束，也广播一次空敌人快照与最终 Wave 状态，
            // 让客户端清理显示实体并显示同一个结束结果。
            EnemySnapshotBroadcastHelper.Broadcast(room, state.ServerTick);
            LootSnapshotBroadcastHelper.Broadcast(room, state.ServerTick);
            WaveStateBroadcastHelper.Broadcast(room, state.ServerTick);
        }

        // 最终快照发送后，如果已经没有仍在进行的 Wave 房间，就停止 Scene 级定时器。
        StopIfNoPlayingRooms(roomManager);
    }

    /// <summary>
    /// 按服务端自己的波次规则生成一只敌人。
    /// Wave 模块在自己的固定 Tick 中调用它，Enemy 模块只负责按当前规则生成一只敌人。
    /// </summary>
    public static void SpawnNextEnemy(Room room)
    {
        // 没有存活玩家时暂停生成；复活后下一次 Tick 会继续当前波次。
        if (!room.Members.Values.Any(player => !player.IsDead))
        {
            return;
        }

        if (room.EnemyWaveIndex < 0 || room.EnemyWaveIndex >= EnemyConstants.Waves.Length ||
            (room.RemainingEnemiesToSpawn <= 0 && room.RemainingBossesToSpawn <= 0))
        {
            return;
        }

        var rule = EnemyConstants.Waves[room.EnemyWaveIndex];
        if (rule.MaxAliveEnemies > 0 && room.Enemies.Count >= rule.MaxAliveEnemies)
        {
            return;
        }

        room.EnemySpawnTimer -= EnemyConstants.TickIntervalSeconds;
        if (room.EnemySpawnTimer > 0f)
        {
            return;
        }

        var anchor = GetAnchorPosition(room);
        var angle = NextRandom01(ref room.EnemyRandomState) * MathF.Tau;
        var positionX = anchor.X + MathF.Cos(angle) * rule.SpawnDistance;
        var positionZ = anchor.Z + MathF.Sin(angle) * rule.SpawnDistance;

        // 随机点可能落在障碍物或地图外；服务端先投影到最近可走格。
        var navigationGrid = NavigationGridStore.Current;
        var projectedX = positionX;
        var projectedZ = positionZ;
        var spawnProjected = navigationGrid != null &&
                             EnemyNavigationSimulation.TryProjectSpawnPosition(
                                 navigationGrid, positionX, positionZ,
                                 out projectedX, out projectedZ);
        if (spawnProjected)
        {
            positionX = projectedX;
            positionZ = projectedZ;
        }
        else if (navigationGrid != null &&
                 EnemyNavigationSimulation.TryProjectSpawnPosition(
                     navigationGrid, anchor.X, anchor.Z,
                     out projectedX, out projectedZ))
        {
            // 候选点附近完全没有可走格时，退回到玩家锚点的可走格，保证实体不会出生在地图外。
            positionX = projectedX;
            positionZ = projectedZ;
            Log.Warning($"[Enemy] Spawn point projected to anchor: RoomId={room.Id}, " +
                        $"Position=({positionX:F2},{positionZ:F2})");
        }
        else if (navigationGrid != null)
        {
            // 导航网格存在但没有任何可投影位置；保留原坐标并记录，便于定位配置或网格问题。
            Log.Warning($"[Enemy] No walkable spawn point: RoomId={room.Id}, " +
                        $"Position=({positionX:F2},{positionZ:F2})");
        }

        var isBoss = room.RemainingEnemiesToSpawn <= 0;
        var enemyType = isBoss
            ? rule.BossType
            : SelectEnemyType(ref room.EnemyRandomState, rule.Options);
        var enemy = Entity.Create<Enemy>(room.Scene);
        enemy.TypeId = enemyType;
        enemy.PositionX = positionX;
        enemy.PositionY = anchor.Y;
        enemy.PositionZ = positionZ;
        enemy.RotationY = angle + MathF.PI;
        enemy.MaxHp = EnemyConstants.GetMaxHp(enemy.TypeId);
        enemy.CurrentHp = enemy.MaxHp;
        enemy.NextContactAttackTime = 0f;
        enemy.NextSpecialAttackTime = 0f;
        room.Enemies.Add(enemy.Id, enemy);

        if (isBoss)
        {
            room.RemainingBossesToSpawn--;
        }
        else
        {
            room.RemainingEnemiesToSpawn--;
        }

        room.EnemySpawnTimer = rule.SpawnInterval;

        Log.Info($"[Enemy] Spawned: RoomId={room.Id}, EnemyId={enemy.Id}, Type={enemy.TypeId}, " +
                 $"Position=({enemy.PositionX:F2},{enemy.PositionY:F2},{enemy.PositionZ:F2})");
    }

    /// <summary>
    /// 按本波候选项的权重选择一个普通敌人类型。
    /// 服务端只保存类型 ID，不读取 Unity 预制体；客户端再根据类型 ID 选择表现预制体。
    /// </summary>
    private static int SelectEnemyType(ref uint randomState, EnemySpawnOption[] options)
    {
        if (options == null || options.Length == 0)
        {
            return EnemyTypes.Normal;
        }

        var totalWeight = 0;
        foreach (var option in options)
        {
            if (option.Weight > 0)
            {
                totalWeight = totalWeight > int.MaxValue - option.Weight
                    ? int.MaxValue
                    : totalWeight + option.Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return EnemyTypes.Normal;
        }

        var roll = (int)(NextRandom01(ref randomState) * totalWeight);
        foreach (var option in options)
        {
            if (option.Weight <= 0)
            {
                continue;
            }

            if (roll < option.Weight)
            {
                return option.Type;
            }

            roll -= option.Weight;
        }

        return EnemyTypes.Normal;
    }

    /// <summary>
    /// 在服务端固定 Tick 中更新一个房间的全部敌人。
    /// 敌人不会读取客户端的 Transform，而是读取服务端保存的 RoomPlayer 位置。
    /// </summary>
    private static void MoveEnemies(Room room)
    {
        if (EnemyConstants.UseAStar)
        {
            if (NavigationGridStore.Current == null)
            {
                // A* 模式没有地图时不能改走直线，否则敌人会穿过不可通行区域。
                return;
            }

            EnemyNavigationSimulation.Move(room, NavigationGridStore.Current);
            ResolveOverlaps(room);
            return;
        }

        // A* 开关关闭，或网格未加载时，保留旧的直线移动逻辑。
        MoveEnemiesDirectly(room);
    }

    /// <summary>旧版直线追踪移动，保留作为可切换模式和 A* 失败时的基础行为。</summary>
    private static void MoveEnemiesDirectly(Room room)
    {
        if (room.Enemies.Count == 0 || room.Members.Count == 0)
        {
            return;
        }

        var step = EnemyConstants.MoveSpeed * EnemyConstants.TickIntervalSeconds;

        foreach (var enemy in room.Enemies.Values)
        {
            if (!EnemyTargeting.TryFindNearestLivingPlayer(room, enemy, out var target, out _))
            {
                // 房间内所有玩家都在死亡倒计时中时，敌人保持当前位置，
                // 不能继续追踪某个已经死亡的玩家尸体。
                continue;
            }

            var directionX = target.PositionX - enemy.PositionX;
            var directionZ = target.PositionZ - enemy.PositionZ;
            var distance = MathF.Sqrt(directionX * directionX + directionZ * directionZ);

            if (distance <= 0.0001f)
            {
                continue;
            }

            // 敌人朝向最近玩家；RotationY 使用 Unity 常见的“绕 Y 轴弧度”。
            enemy.RotationY = MathF.Atan2(directionX, directionZ);

            // 单机的普通敌人与 Boss 继承 EnemyMoveToPlayerJob：持续向玩家靠近，
            // 没有主动“保持距离”的规则。后续接入服务端碰撞和近战攻击时，
            // 再由那套权威战斗规则处理接触、伤害和阻挡。
            if (enemy.TypeId != EnemyTypes.Ranged)
            {
                // 服务端暂时没有 Unity Physics 的接触解算；最后一步限制为剩余距离，
                // 防止敌人越过玩家后在下一 Tick 来回穿过目标点。
                var moveDistance = MathF.Min(step, distance);
                enemy.PositionX += directionX / distance * moveDistance;
                enemy.PositionZ += directionZ / distance * moveDistance;
                continue;
            }

            // 单机远程敌人的规则不同：距离大于停止距离就靠近，
            // 距离小于停止距离就后退，使它保持可射击的安全间隔。
            // 预留一个移动步长可避免单次 Tick 越过目标距离后产生来回抖动。
            var stopDistance = EnemyConstants.RangedStoppingDistance;
            if (distance > stopDistance + step)
            {
                enemy.PositionX += directionX / distance * step;
                enemy.PositionZ += directionZ / distance * step;
            }
            else if (distance < stopDistance - step)
            {
                enemy.PositionX -= directionX / distance * step;
                enemy.PositionZ -= directionZ / distance * step;
            }
        }

        // 移动完成后统一处理水平分离，避免敌人相互重叠或穿入玩家。
        // 这不是客户端表现修正，而是服务端权威位置的一部分，客户端收到的快照会保持一致。
        ResolveOverlaps(room);
    }

    /// <summary>
    /// 用简单的水平圆形占位近似 Unity Physics 的碰撞分离。
    /// Fantasy 服务端 Entity 本身没有 Unity PhysicsCollider，不能依靠加组件自动碰撞，
    /// 所以在固定 Tick 中显式把重叠实体推回到最小间距之外。
    /// </summary>
    private static void ResolveOverlaps(Room room)
    {
        // 一次分离可能把敌人推向另一个对象，因此重复少量次数让多个重叠对象稳定散开。
        // 当前 V1 房间人数和第一波敌人数量都很小，固定 3 次比引入复杂物理求解更直观。
        for (var iteration = 0; iteration < 3; iteration++)
        {
            foreach (var enemy in room.Enemies.Values)
            {
                foreach (var player in room.Members.Values)
                {
                    if (!player.IsDead)
                    {
                        SeparateFromPoint(
                            enemy,
                            player.PositionX,
                            player.PositionZ,
                            EnemyConstants.EnemyPlayerSeparationDistance);
                    }
                }
            }

            var enemies = room.Enemies.Values.ToArray();
            for (var firstIndex = 0; firstIndex < enemies.Length; firstIndex++)
            {
                for (var secondIndex = firstIndex + 1; secondIndex < enemies.Length; secondIndex++)
                {
                    SeparateEnemies(enemies[firstIndex], enemies[secondIndex]);
                }
            }
        }
    }

    /// <summary>把一个敌人从指定的玩家位置外推到最小允许距离。</summary>
    private static void SeparateFromPoint(Enemy enemy, float pointX, float pointZ, float minimumDistance)
    {
        var offsetX = enemy.PositionX - pointX;
        var offsetZ = enemy.PositionZ - pointZ;
        var distanceSq = offsetX * offsetX + offsetZ * offsetZ;
        var minimumDistanceSq = minimumDistance * minimumDistance;
        if (distanceSq >= minimumDistanceSq)
        {
            return;
        }

        var distance = MathF.Sqrt(distanceSq);
        var direction = GetSeparationDirection(offsetX, offsetZ, enemy.Id);
        var correction = minimumDistance - distance;
        enemy.PositionX += direction.X * correction;
        enemy.PositionZ += direction.Z * correction;
    }

    /// <summary>将两个重叠敌人沿连线向相反方向各推开一半重叠量。</summary>
    private static void SeparateEnemies(Enemy first, Enemy second)
    {
        var offsetX = first.PositionX - second.PositionX;
        var offsetZ = first.PositionZ - second.PositionZ;
        var distanceSq = offsetX * offsetX + offsetZ * offsetZ;
        var minimumDistance = EnemyConstants.EnemyEnemySeparationDistance;
        if (distanceSq >= minimumDistance * minimumDistance)
        {
            return;
        }

        var distance = MathF.Sqrt(distanceSq);
        var direction = GetSeparationDirection(offsetX, offsetZ, first.Id ^ second.Id);
        var correction = (minimumDistance - distance) * 0.5f;
        first.PositionX += direction.X * correction;
        first.PositionZ += direction.Z * correction;
        second.PositionX -= direction.X * correction;
        second.PositionZ -= direction.Z * correction;
    }

    /// <summary>
    /// 返回安全的水平分离方向；两个实体完全重合时用 ID 生成稳定方向，
    /// 避免依赖随机数导致不同服务器或不同 Tick 的结果不一致。
    /// </summary>
    private static (float X, float Z) GetSeparationDirection(float offsetX, float offsetZ, long seed)
    {
        var length = MathF.Sqrt(offsetX * offsetX + offsetZ * offsetZ);
        if (length > 0.0001f)
        {
            return (offsetX / length, offsetZ / length);
        }

        var angle = (seed & 0xFFFF) / 65536f * MathF.Tau;
        return (MathF.Cos(angle), MathF.Sin(angle));
    }

    private static (float X, float Y, float Z) GetAnchorPosition(Room room)
    {
        foreach (var player in room.Members.Values)
        {
            if (player.IsDead)
            {
                continue;
            }

            return (player.PositionX, player.PositionY, player.PositionZ);
        }

        return (0f, 0f, 0f);
    }

    private static float NextRandom01(ref uint state)
    {
        if (state == 0)
        {
            state = 1;
        }

        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0x00FFFFFF) / 16777216f;
    }
}
