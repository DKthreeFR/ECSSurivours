using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>验证玩家拾取意图，并把掉落物收益写入服务端玩家状态。</summary>
public sealed class C2G_PickupLootMessageHandler : Message<C2G_PickupLootMessage>
{
    /// <summary>按当前 Session、玩家位置和拾取范围确认一次掉落。</summary>
    protected override async FTask Run(Session session, C2G_PickupLootMessage message)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        if (manager == null || !manager.TryGetRoomPlayer(session, out var room, out var player) ||
            room.State != Room.PlayingState || room.WaveState != Room.WavePlayingState ||
            player.IsDead || player.IsSettlementInputLocked)
        {
            await FTask.CompletedTask;
            return;
        }

        if (!room.LootDrops.TryGetValue(message.DropId, out var drop))
        {
            await FTask.CompletedTask;
            return;
        }

        var dx = drop.PositionX - player.PositionX;
        var dz = drop.PositionZ - player.PositionZ;
        var range = MathF.Max(0.1f, player.PickupRange);
        if (dx * dx + dz * dz > range * range)
        {
            await FTask.CompletedTask;
            return;
        }

        var dropType = drop.DropType;
        var dropValue = drop.Value;
        var removedDropId = drop.Id;
        if (!LootDropHelper.TryRemove(room, message.DropId, out _))
        {
            await FTask.CompletedTask;
            return;
        }

        if (dropType == LootDropTypes.Gold)
        {
            player.Gold += Math.Max(0, (int)MathF.Round(dropValue));
        }
        else if (dropType == LootDropTypes.Experience)
        {
            AddExperience(player, MathF.Max(0f, dropValue));
        }

        // 先广播拾取表现事件，让其他客户端立即看到“谁拾取了它”；
        // 金币和经验仍由下一份玩家快照同步，客户端不能凭事件自行加数值。
        LootSnapshotBroadcastHelper.BroadcastPicked(room, removedDropId, player.Id);

        Log.Info($"[Loot] Picked: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"DropId={removedDropId}, Type={dropType}, Value={dropValue:0.##}");
        await FTask.CompletedTask;
    }

    /// <summary>增加经验并把本次达到的升级次数累加到属性结算状态。</summary>
    private static void AddExperience(RoomPlayer player, float value)
    {
        player.Experience += value;
        while (player.Experience >= player.NextLevelExperience)
        {
            player.Experience -= player.NextLevelExperience;
            player.Level++;
            player.NextLevelExperience += MathF.Max(0.1f, player.ExperiencePerLevel);
            player.PendingUpgradeSelections++;
        }
    }
}
