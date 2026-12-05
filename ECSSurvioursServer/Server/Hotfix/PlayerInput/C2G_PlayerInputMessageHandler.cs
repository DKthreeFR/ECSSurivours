using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 接收客户端移动意图的玩家输入模块消息处理器。
/// 当前阶段只验证并保存输入，位置计算由后续固定 Tick 系统负责。
/// </summary>
public sealed class C2G_PlayerInputMessageHandler : Message<C2G_PlayerInputMessage>
{
    /// <summary>
    /// 从当前 Session 反查房间成员，校验输入并保存最新方向。
    /// 处理器不接受客户端提交的 RoomPlayerId，也不直接采用客户端坐标。
    /// </summary>
    /// <param name="session">Fantasy 为当前网络连接维护的服务端 Session。</param>
    /// <param name="message">客户端发送的移动方向和输入序号。</param>
    /// <returns>表示输入处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, C2G_PlayerInputMessage message)
    {
        // Session 是服务端识别网络操作者的依据。
        // 客户端没有提交 RoomPlayerId 的权限，服务端必须从连接本身反查身份。
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        if (roomManager == null ||
            !roomManager.TryGetRoomPlayer(session, out var room, out var player))
        {
            Log.Warning($"[PlayerInput] Input ignored: SessionId={session.Id}, reason=Session is not in a valid room");
            await FTask.CompletedTask;
            return;
        }

        if (room.State != Room.PlayingState)
        {
            // 大厅阶段可以准备和开始，但不能把移动输入写入正在等待的房间。
            Log.Warning($"[PlayerInput] Input ignored: RoomId={room.Id}, RoomState={room.State}, reason=Room is not playing");
            await FTask.CompletedTask;
            return;
        }

        if (!TryNormalizeInput(message.MoveX, message.MoveZ, out var moveX, out var moveZ))
        {
            // NaN、Infinity 等异常浮点值不能进入服务端模拟，否则会污染整个玩家位置状态。
            Log.Warning($"[PlayerInput] Input ignored: RoomId={room.Id}, RoomPlayerId={player.Id}, reason=Invalid direction");
            await FTask.CompletedTask;
            return;
        }

        // 网络包可能乱序到达。例如 Tick=10 先到，Tick=9 后到。
        // 旧输入不能覆盖新输入，否则玩家会突然按旧方向移动。
        if (message.InputTick <= player.LastReceivedInputTick)
        {
            await FTask.CompletedTask;
            return;
        }

        // LastReceivedInputTick 初始为 -1，因此第一次有效输入可以被记录到日志。
        var isFirstInput = player.LastReceivedInputTick < 0;

        // 这里只保存意图，不更新 PositionX/PositionZ。
        // 真正的位移必须等待 Movement 模块的固定 Tick，避免网络包节奏影响速度。
        player.InputMoveX = player.IsSettlementInputLocked ? 0f : moveX;
        player.InputMoveZ = player.IsSettlementInputLocked ? 0f : moveZ;
        player.LastReceivedInputTick = message.InputTick;

        if (isFirstInput)
        {
            Log.Info($"[PlayerInput] First input received: RoomId={room.Id}, RoomPlayerId={player.Id}, InputTick={message.InputTick}");
        }

        await FTask.CompletedTask;
    }

    /// <summary>
    /// 将客户端输入限制在单位圆内，避免同时按两个方向时产生超出单轴速度的对角线加速。
    /// </summary>
    /// <param name="moveX">客户端提交的水平输入。</param>
    /// <param name="moveZ">客户端提交的深度输入。</param>
    /// <param name="normalizedX">归一化后的水平输入。</param>
    /// <param name="normalizedZ">归一化后的深度输入。</param>
    /// <returns>输入是有限数值时返回 true。</returns>
    private static bool TryNormalizeInput(float moveX, float moveZ,
        out float normalizedX, out float normalizedZ)
    {
        normalizedX = 0f;
        normalizedZ = 0f;

        if (!float.IsFinite(moveX) || !float.IsFinite(moveZ))
        {
            // float 可以表示 NaN 和 Infinity；这两类值虽然是合法底层类型，
            // 但不是可用于游戏移动的有效输入。
            return false;
        }

        // 使用平方长度避免先开平方。
        // 例如 (1,1) 的长度平方是 2，说明对角线输入超过单位长度。
        var lengthSquared = moveX * moveX + moveZ * moveZ;
        if (!float.IsFinite(lengthSquared))
        {
            return false;
        }

        if (lengthSquared > 1f)
        {
            // 将超过单位圆的输入缩放回单位圆边界。
            // 这样横向速度为 1、纵向速度为 1 时不会比单轴速度快 sqrt(2) 倍。
            var scale = 1f / MathF.Sqrt(lengthSquared);
            moveX *= scale;
            moveZ *= scale;
        }

        normalizedX = moveX;
        normalizedZ = moveZ;
        return true;
    }
}
