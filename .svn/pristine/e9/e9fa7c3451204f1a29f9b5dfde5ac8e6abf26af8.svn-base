using Fantasy.Entitas.Interface;
using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 把 Fantasy 的网络连接销毁事件接入 Room 模块的业务生命周期。
/// 网络层因为主动退出、KCP 断开、心跳超时或异常而销毁 Session 时，都会经过这里。
/// </summary>
public sealed class SessionRoomLifecycleSystem : DestroySystem<Session>
{
    /// <summary>
    /// 从房间注册表中移除已断开的成员，并同步处理房间和移动循环的后续生命周期。
    /// </summary>
    /// <param name="session">Fantasy 正在销毁的服务端 Session。</param>
    protected override void Destroy(Session session)
    {
        // 无论是主动断开、超时还是被顶下线，都解除账号在线占用。
        OnlineAccountRegistry.RemoveBySession(session.Id);

        // Entity.Dispose 会先调用 DestroySystem，之后才清空 Session.Id 和 Session.Scene；
        // 因而这里可以安全读取两者。RoomPlayer.Session 的 EntityReference 则已经失效，
        // 所以房间清理必须使用 RoomPlayer 创建时保存的 SessionId 纯值。
        var roomManager = session.Scene?.GetComponent<RoomManagerComponent>();
        //玩家断线 尝试移除玩家sessions实体
        if (roomManager == null ||
            !roomManager.TryRemoveRoomMember(
                session.Id,
                out var remainingRoom,
                out var removedRoomId,
                out var removedRoomPlayerId))
        {
            return;
        }

        // 仍有成员时，把移除后的权威名单推送给他们，让客户端删除对应远端 ECS 玩家。
        if (remainingRoom != null)
        {
            RoomStateBroadcastHelper.Broadcast(remainingRoom);
            Log.Info(
                $"[Room] Member disconnected: RoomId={removedRoomId}, " +
                $"RoomPlayerId={removedRoomPlayerId}, RemainingPlayers={remainingRoom.Members.Count}");
        }
        else
        {
            Log.Info(
                $"[Room] Removed empty room after disconnect: RoomId={removedRoomId}, " +
                $"RoomPlayerId={removedRoomPlayerId}");
        }

        // 只要还有一个 Playing 房间，所有房间共用的 Scene 级 30Hz 时钟就必须继续运行。
        PlayerMovementSimulationRunner.StopIfNoPlayingRooms(roomManager);
        EnemySimulationRunner.StopIfNoPlayingRooms(roomManager);
    }
}
