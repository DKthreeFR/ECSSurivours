using System;
using Fantasy.Network;

namespace Fantasy;

/// <summary>向房间成员广播当前仍存在的全部掉落物。</summary>
public static class LootSnapshotBroadcastHelper
{
    /// <summary>向房间所有成员立即广播一次已经确认的拾取事件。</summary>
    public static void BroadcastPicked(Room room, long dropId, long roomPlayerId)
    {
        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_LootPickedMessage.Create();
            message.RoomId = room.Id;
            message.DropId = dropId;
            message.RoomPlayerId = roomPlayerId;
            try
            {
                session.Send(message);
            }
            finally
            {
                message.Dispose();
            }
        }
    }

    /// <summary>为一个房间发送完整掉落物快照。</summary>
    public static void Broadcast(Room room, long serverTick)
    {
        if (room.LootDrops.Count > 0 && serverTick % 10 == 0)
        {
            Log.Info($"[Loot] Snapshot broadcast: RoomId={room.Id}, " +
                     $"ServerTick={serverTick}, Drops={room.LootDrops.Count}");
        }

        // 吸附目标只取决于房间权威位置，与接收快照的客户端无关；
        // 每个掉落只计算一次，避免成员数量乘以掉落数量的重复计算。
        foreach (var drop in room.LootDrops.Values)
        {
            drop.AttractedRoomPlayerId = FindAttractedPlayer(room, drop);
        }

        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_LootSnapshotMessage.Create();
            message.RoomId = room.Id;
            message.ServerTick = serverTick;
            foreach (var drop in room.LootDrops.Values)
            {
                var state = LootDropState.Create();
                state.DropId = drop.Id;
                state.DropType = drop.DropType;
                state.PositionX = drop.PositionX;
                state.PositionY = drop.PositionY;
                state.PositionZ = drop.PositionZ;
                state.Value = drop.Value;
                state.AttractedRoomPlayerId = drop.AttractedRoomPlayerId;
                message.Drops.Add(state);
            }

            try
            {
                session.Send(message);
            }
            finally
            {
                message.Dispose();
            }
        }
    }

    /// <summary>
    /// 使用服务端权威位置选择最近的存活玩家作为吸附目标。
    /// 所有客户端收到相同的目标 ID 后只播放表现，不再各自用插值位置重复判定。
    /// </summary>
    private static long FindAttractedPlayer(Room room, LootDrop drop)
    {
        var targetId = 0L;
        var nearestDistanceSq = float.MaxValue;
        foreach (var player in room.Members.Values)
        {
            if (player.IsDead || player.IsSettlementInputLocked)
            {
                continue;
            }

            var dx = drop.PositionX - player.PositionX;
            var dz = drop.PositionZ - player.PositionZ;
            var distanceSq = dx * dx + dz * dz;
            var range = MathF.Max(0f, player.PickupRange);
            if (range <= 0f || distanceSq > range * range || distanceSq >= nearestDistanceSq)
            {
                continue;
            }

            nearestDistanceSq = distanceSq;
            targetId = player.Id;
        }

        return targetId;
    }
}
