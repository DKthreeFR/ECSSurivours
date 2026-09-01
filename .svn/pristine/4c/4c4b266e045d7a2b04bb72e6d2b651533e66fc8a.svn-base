using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>保存当前成员选择的角色和初始武器。</summary>
public sealed class C2G_SelectLoadoutRequestHandler : MessageRPC<C2G_SelectLoadoutRequest, G2C_SelectLoadoutResponse>
{
    protected override async FTask Run(Session session, C2G_SelectLoadoutRequest request,
        G2C_SelectLoadoutResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !manager.TrySelectLoadout(session, request.CharacterId, request.WeaponId,
                out var room, out var player, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Loadout] Select rejected: SessionId={session.Id}, ErrorCode={response.ErrorCode}");
            return;
        }

        response.CharacterId = player.CharacterId;
        response.WeaponId = player.WeaponId;
        reply();
        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Loadout] Selected: RoomId={room.Id}, RoomPlayerId={player.Id}, CharacterId={player.CharacterId}, WeaponId={player.WeaponId}");
        await FTask.CompletedTask;
    }
}
