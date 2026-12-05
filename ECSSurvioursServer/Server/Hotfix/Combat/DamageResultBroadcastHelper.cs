using Fantasy.Network;

namespace Fantasy;

/// <summary>结算后每个攻击者每 Tick 收一批自己的伤害；不改变原有按目标汇总扣血。</summary>
public static class DamageResultBroadcastHelper
{
    public static void Send(Room room, long serverTick)
    {
        if (room.PendingDamageNumbers.Count == 0) return;
        foreach (var player in room.Members.Values)
        {
            var session = player.Session.Value;
            if (session == null || session.IsDisposed) continue;
            using var message = G2C_WeaponHitResultMessage.Create();
            message.RoomId = room.Id;
            message.RoomPlayerId = player.Id;
            message.ServerTick = serverTick;
            foreach (var damage in room.PendingDamageNumbers)
            {
                if (damage.PlayerId != player.Id ||
                    !room.ResolvedDamageNumberTargets.Contains(damage.EnemyId)) continue;
                var result = EnemyDamageResult.Create();
                result.HitSequence = damage.HitSequence;
                result.EnemyId = damage.EnemyId;
                result.Damage = damage.Damage;
                result.PositionX = damage.X;
                result.PositionY = damage.Y;
                result.PositionZ = damage.Z;
                message.Results.Add(result);
            }
            if (message.Results.Count == 0) continue;
            try
            {
                session.Send(message);
            }
            catch (Exception exception)
            {
                // 表现消息失败不能打断扣血、波次推进或伤害缓冲清理。
                Log.Warning($"[DamageNumbers] Send failed: PlayerId={player.Id}, {exception.Message}");
            }
        }
    }
}
