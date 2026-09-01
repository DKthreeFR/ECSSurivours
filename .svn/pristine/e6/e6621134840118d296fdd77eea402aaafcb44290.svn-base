using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 大厅房间列表的服务端入口。只公开仍可以加入的等待中房间，选择角色或游戏中的房间不再出现在大厅。
/// </summary>
public sealed class C2G_QueryRoomListRequestHandler : MessageRPC<C2G_QueryRoomListRequest, G2C_QueryRoomListResponse>
{
    /// <summary>从当前 Gate Scene 的房间注册表复制一份只读大厅视图。</summary>
    protected override async FTask Run(Session session, C2G_QueryRoomListRequest request,
        G2C_QueryRoomListResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        if (manager != null)
        {
            foreach (var room in manager.Rooms.Values)
            {
                // 已进入选人或游戏的房间无法加入，不让大厅展示无法操作的过期入口。
                if (room.State != Room.WaitingState)
                {
                    continue;
                }

                var item = LobbyRoomState.Create();
                item.RoomId = room.Id;
                item.RoomName = room.Name;
                item.CurrentPlayerCount = room.Members.Count;
                item.MaxPlayerCount = room.MaxPlayerCount;
                response.Rooms.Add(item);
            }
        }

        await FTask.CompletedTask;
    }
}
