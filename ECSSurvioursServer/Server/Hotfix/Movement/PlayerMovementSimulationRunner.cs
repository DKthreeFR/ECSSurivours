using System;
using System.Diagnostics;
using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// Movement 模块的服务端固定 Tick 运行器。
///
/// 当前 V1 不使用 UpdateSystem 驱动移动，而是在房间开始后注册 Fantasy
/// Scene 的 RepeatedTimer。这样“什么时候启动”和“每次 Tick 做什么”都集中在
/// Movement 模块中，Room 模块只负责在房间状态切换后调用 Start。
/// </summary>
public static class PlayerMovementSimulationRunner
{
    private const double FixedTickSeconds = 1d / MovementConstants.TickRate;

    /// <summary>
    /// 为当前 Gate Scene 启动唯一的 30Hz 权威模拟时钟。
    /// 玩家每个 Tick 都更新；敌人等低频系统由该时钟按分频执行。
    /// </summary>
    /// <param name="roomManager">当前 Scene 的房间注册表。</param>
    public static void StartFixedTick(RoomManagerComponent roomManager)
    {
        // MovementSimulationState 必须作为 Scene 组件添加，而不是仅用 Entity.Create 创建根实体。
        // 后面的 StopIfNoPlayingRooms 通过 Scene.GetComponent 查找它；两边共享同一个组件，
        // 才能在最后一个房间结束时取回并注销正确的 TimerId。
        var simulationState = roomManager.Scene.GetOrAddComponent<MovementSimulationState>();

        if (simulationState.TimerId != 0)
        {
            return;
        }

        // 不能把 Timer 的回调次数等同于真实经过的 Tick：敌人模拟偶尔超过 33ms 时，
        // 下一次唤醒仍必须按真实到期时间补齐。故从启动时刻起持续累积单调时间。
        simulationState.LastTimerTimestamp = Stopwatch.GetTimestamp();
        simulationState.PendingSimulationSeconds = 0d;
        ScheduleNextFixedTick(roomManager, simulationState);

        Log.Info(
            $"[Movement] Fixed Tick timer started: Rate={MovementConstants.TickRate}Hz");
    }

    /// <summary>
    /// 当当前 Scene 已不存在任何 Playing 房间时停止统一模拟时钟。
    /// 定时器是 Scene 级资源而不是玩家资源，所以必须在最后一个进行中房间结束后主动注销；
    /// 否则即使所有客户端已断线，服务端仍会继续执行空的固定 Tick 和诊断日志。
    /// </summary>
    /// <param name="roomManager">当前 Scene 的房间注册表。</param>
    public static void StopIfNoPlayingRooms(RoomManagerComponent roomManager)
    {
        foreach (var room in roomManager.Rooms.Values)
        {
            if (room.State == Room.PlayingState && room.WaveState == Room.WavePlayingState)
            {
                return;
            }
        }

        var simulationState = roomManager.Scene.GetComponent<MovementSimulationState>();
        if (simulationState == null || simulationState.TimerId == 0)
        {
            return;
        }

        roomManager.Scene.TimerComponent.Net.Remove(ref simulationState.TimerId);
        // MovementSimulationState 也是 Scene 级时钟状态。停止定时器即可，保留实体和
        // ServerTick，确保下一局的位置快照仍然使用递增序号，不会被客户端判定为旧包。
        simulationState.LastTimerTimestamp = 0;
        simulationState.PendingSimulationSeconds = 0d;
        Log.Info("[Movement] Fixed Tick timer stopped: no playing rooms remain.");
    }

    /// <summary>
    /// 按真实经过时间推进固定 Tick。
    /// 每次都在执行模拟前预约下一个逻辑 Tick 的到期时间；即使本次敌人计算很慢，
    /// 下一个 Timer 也会在回调结束后立即补上，而不会把之后的整个节奏向后平移。
    /// </summary>
    /// <param name="roomManager">当前 Scene 的房间注册表。</param>
    /// <param name="simulationState">Movement 模块自己的时钟状态。</param>
    private static void RunAccumulatedTicks(RoomManagerComponent roomManager,
        MovementSimulationState simulationState, long firedTimerId)
    {
        // OnceTimer 已经从调度器移除；若这份回调在 Stop 后才被执行，或者属于一局
        // 旧的待执行回调，不能让它重新注册时钟。
        if (simulationState.TimerId != firedTimerId)
        {
            return;
        }

        var now = Stopwatch.GetTimestamp();
        if (simulationState.LastTimerTimestamp == 0)
        {
            simulationState.LastTimerTimestamp = now;
            return;
        }

        var elapsedSeconds = (double)(now - simulationState.LastTimerTimestamp) / Stopwatch.Frequency;
        simulationState.LastTimerTimestamp = now;
        if (elapsedSeconds > 0d)
        {
            simulationState.PendingSimulationSeconds += elapsedSeconds;
        }

        var ticksToRun = Math.Min(
            (int)(simulationState.PendingSimulationSeconds / FixedTickSeconds),
            MovementConstants.MaxCatchUpTicksPerTimerCallback);

        // 先从累计时间中预扣本批固定步长，再预约下一次。这样预约的是“本批之后”
        // 的实际到期点；本次执行敌人寻路花费的时间会被计入下一次的累计时间，且到期后
        // 会立即被 Fantasy 的下一轮 Update 处理，而不会再额外等待一个完整 Tick。
        simulationState.PendingSimulationSeconds -= ticksToRun * FixedTickSeconds;
        ScheduleNextFixedTick(roomManager, simulationState);

        for (var tickIndex = 0; tickIndex < ticksToRun; tickIndex++)
        {
            RunSingleFixedTick(roomManager, simulationState);

            // RunSingleFixedTick 可能在最后一个房间结束时注销定时器；
            // 此时不能继续消费已经属于下一局的累计时间。
            if (simulationState.TimerId == 0)
            {
                return;
            }
        }
    }

    /// <summary>按当前累计时间预约下一个尚未到期的固定 Tick。</summary>
    private static void ScheduleNextFixedTick(RoomManagerComponent roomManager,
        MovementSimulationState simulationState)
    {
        var secondsUntilNextTick = Math.Max(
            0d, FixedTickSeconds - simulationState.PendingSimulationSeconds);
        // Fantasy Timer 的精度是毫秒。向上取整可保证不会在逻辑 Tick 尚未到期时空转，
        // 当已有积压时至少等待 1ms，给当前 Scene 的其他事件处理一个机会。
        var delayMilliseconds = Math.Max(1L, (long)Math.Ceiling(secondsUntilNextTick * 1000d));
        long timerId = 0;
        timerId = roomManager.Scene.TimerComponent.Net.OnceTimer(
            delayMilliseconds,
            () => RunAccumulatedTicks(roomManager, simulationState, timerId));
        simulationState.TimerId = timerId;
    }

    /// <summary>执行一个确定的 1/30 秒权威模拟步骤。</summary>
    private static void RunSingleFixedTick(RoomManagerComponent roomManager,
        MovementSimulationState simulationState)
    {
        simulationState.ServerTick++;

        // 先更新玩家权威位置。敌人随后读取这一 Tick 的最新玩家位置，
        // 顺序：玩家移动 -> 收集敌人命中 -> 统一伤害结算 -> 波次推进 -> 快照广播。
        SimulatePlayingRooms(roomManager);

        // 敌人仍保持 10Hz 的实际模拟成本，但不再拥有第二个独立 Timer。
        // 30Hz 全局时钟每 3 Tick 调用一次敌人模块。
        var isEnemyTick = simulationState.ServerTick %
                          (MovementConstants.TickRate / EnemyConstants.TickRate) == 0;
        if (isEnemyTick)
        {
            EnemySimulationRunner.SimulateFromUnifiedTick(roomManager, simulationState.ServerTick);
        }

        RoomDamageSimulation.ResolvePlayingRooms(roomManager, simulationState.ServerTick);

        if (isEnemyTick)
        {
            EnemySimulationRunner.CompleteUnifiedTick(roomManager, simulationState.ServerTick);
        }

        // 在敌人攻击可能改变玩家血量后，再广播同一个全局 Tick 的完整玩家快照。
        PlayerSnapshotBroadcastHelper.BroadcastPlayingRooms(
            roomManager, simulationState.ServerTick);

        // 所有进行中房间都结束后，释放 Scene 级定时器，避免没有玩法状态时继续空转。
        StopIfNoPlayingRooms(roomManager);

        // 每秒输出一次，确认定时器即使在玩家没有移动输入时也仍在工作。
        if (simulationState.ServerTick - simulationState.LastDiagnosticServerTick >= MovementConstants.TickRate)
        {
            simulationState.LastDiagnosticServerTick = simulationState.ServerTick;
            Log.Info(
                $"[Movement] System active: ServerTick={simulationState.ServerTick}, " +
                $"Rooms={roomManager.Rooms.Count}");
        }
    }

    /// <summary>
    /// 执行一个固定 Tick，读取 PlayerInput 模块保存的最新输入意图，
    /// 更新所有正在游戏房间的服务端权威位置。
    /// </summary>
    /// <param name="roomManager">当前 Scene 的房间注册表。</param>
    /// 把所有在运行中的房间里的玩家位置变化进行模拟写入
    private static void SimulatePlayingRooms(RoomManagerComponent roomManager)
    {
        foreach (var room in roomManager.Rooms.Values)
        {
            if (room.State != Room.PlayingState || room.WaveState != Room.WavePlayingState)
            {
                continue;
            }

            foreach (var player in room.Members.Values)
            {
                if (player.IsDead)
                {
                    player.InputMoveX = 0f;
                    player.InputMoveZ = 0f;
                    player.RespawnTicksRemaining = Math.Max(0, player.RespawnTicksRemaining - 1);
                    if (player.RespawnTicksRemaining == 0)
                    {
                        player.IsDead = false;
                        player.CurrentHp = player.MaxHp;
                        player.PositionX = 0f;
                        player.PositionY = 0f;
                        player.PositionZ = 0f;
                        Log.Info($"[Combat] Player respawned: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                                 $"Hp={player.CurrentHp}/{player.MaxHp}");
                    }

                    continue;
                }

                // 同时清除已缓存的方向；不能只忽略新输入，否则角色会沿旧方向滑动。
                if (player.IsSettlementInputLocked)
                {
                    player.InputMoveX = 0f;
                    player.InputMoveZ = 0f;
                    player.LastProcessedInputTick = player.LastReceivedInputTick;
                    continue;
                }

                // 输入是方向意图；真正的位置变化只在服务端固定 Tick 中发生。
                // MoveSpeed 是服务端结算后的当前权威属性（例如帽子会使其 +5），
                // 绝不能回退到基础配置 MovementConstants.PlayerMoveSpeed。
                var moveSpeed = MathF.Max(0f, player.MoveSpeed);
                player.PositionX += player.InputMoveX * moveSpeed * MovementConstants.TickDeltaTime;
                player.PositionZ += player.InputMoveZ * moveSpeed * MovementConstants.TickDeltaTime;

                // 告诉客户端：服务端已经处理到该玩家最近收到的输入序号。
                player.LastProcessedInputTick = player.LastReceivedInputTick;
            }
        }
    }
}
