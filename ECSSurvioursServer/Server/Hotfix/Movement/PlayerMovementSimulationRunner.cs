using System;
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
    /// <summary>
    /// 为当前 Gate Scene 启动唯一的 30Hz 移动定时器。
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

        simulationState.TimerId = roomManager.Scene.TimerComponent.Net.RepeatedTimer(
            MovementConstants.TickIntervalMilliseconds,
            () => RunFixedTick(roomManager, simulationState));

        Log.Info(
            $"[Movement] Fixed Tick timer started: IntervalMs={MovementConstants.TickIntervalMilliseconds}");
    }

    /// <summary>
    /// 当当前 Scene 已不存在任何 Playing 房间时停止 Movement 的重复定时器。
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
        Log.Info("[Movement] Fixed Tick timer stopped: no playing rooms remain.");
    }

    /// <summary>
    /// 定时器每次触发时执行一个完整的服务端固定 Tick。
    /// </summary>
    /// <param name="roomManager">当前 Scene 的房间注册表。</param>
    /// <param name="simulationState">Movement 模块自己的时钟状态。</param>
    private static void RunFixedTick(RoomManagerComponent roomManager,
        MovementSimulationState simulationState)
    {
        simulationState.ServerTick++;

        // 先计算整个房间的权威位置，再生成同一个 ServerTick 的完整快照。
        SimulatePlayingRooms(roomManager);
        //广播给客户端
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

                // 输入是方向意图；真正的位置变化只在服务端固定 Tick 中发生。
                // 位移公式：方向 * 速度 * 固定时间步长。
                player.PositionX += player.InputMoveX * MovementConstants.PlayerMoveSpeed * MovementConstants.TickDeltaTime;
                player.PositionZ += player.InputMoveZ * MovementConstants.PlayerMoveSpeed * MovementConstants.TickDeltaTime;

                // 告诉客户端：服务端已经处理到该玩家最近收到的输入序号。
                player.LastProcessedInputTick = player.LastReceivedInputTick;
            }
        }
    }
}
