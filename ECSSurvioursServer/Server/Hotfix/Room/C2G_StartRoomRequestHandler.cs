using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
    /// 房主推进大厅或角色选择阶段的服务端业务入口。
/// </summary>
public sealed class C2G_StartRoomRequestHandler : MessageRPC<C2G_StartRoomRequest, G2C_StartRoomResponse>
{
    /// <summary>
    /// 校验当前连接的房主身份和所有成员准备状态，然后切换房间到游戏中阶段。
    /// 这里只改变房间状态，不负责加载地图或生成玩家；那些属于后续游戏启动流程。
    /// </summary>
    /// <param name="session">Fantasy 当前网络连接。</param>
    /// <param name="request">开始游戏请求。本协议没有字段，身份来自 Session。</param>
    /// <param name="response">返回成功状态或可预期业务错误码。</param>
    /// <param name="reply">Fantasy RPC 的提前回复回调；本处理器交由基类在方法结束时发送响应。</param>
    /// <returns>表示 Handler 处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, C2G_StartRoomRequest request,
        G2C_StartRoomResponse response, Action reply)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        var errorCode = 0u;
        Room room = null!;
        //获得房间是否正常开启
        var started = roomManager != null && roomManager.TryAdvanceRoom(session, out room, out errorCode);
        
        //如果房间没能正常启动
        if (!started)
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Room] Start rejected: SessionId={session.Id}, ErrorCode={response.ErrorCode}");
            await FTask.CompletedTask;
            return;
        }
        
        //房间正常启动 将房间id和房间状态返回给客户端
        response.RoomId = room.Id;
        response.RoomState = room.State;

        // 先确认服务端已经切换阶段，再广播状态。
        reply();

        if (room.State == Room.SelectingState)
        {
            RoomStateBroadcastHelper.Broadcast(room);
            Log.Info($"[Room] Entered character selection: RoomId={room.Id}, Players={room.Members.Count}");
            await FTask.CompletedTask;
            return;
        }

        // 房间从选择阶段进入 Playing 后才启动 Movement 模块的固定 Tick。
        // 定时器属于 Scene 生命周期，所有房间共用同一个 30Hz 服务端时钟。
        PlayerMovementSimulationRunner.StartFixedTick(roomManager!);

        // Enemy 模块登记到同一个 30Hz 时钟中，每 3 Tick 执行一次生成/模拟/广播。
        // 它读取服务端波次配置，不读取客户端的 EnemyWaveConfigSO，也不接受客户端提交的敌人状态。
        // 这也是服务端开始产生怪物的地方：收到客户端开始游戏请求后初始化首波状态。
        EnemySimulationRunner.Start(roomManager!, room);
        
        //向房间内客户端玩家广播房间信息
        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Room] Started: RoomId={room.Id}, State={room.State}, Players={room.Members.Count}");
        await FTask.CompletedTask;
    }
}
