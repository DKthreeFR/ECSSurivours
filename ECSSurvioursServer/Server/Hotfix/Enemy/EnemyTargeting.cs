using System;

namespace Fantasy;

/// <summary>
/// Enemy 模块统一的玩家目标查询。
/// 移动追踪和攻击必须使用同一份“最近存活玩家”规则，避免一边追尸体、一边攻击活人。
/// </summary>
public static class EnemyTargeting
{
    /// <summary>查找距离敌人最近的存活房间成员。</summary>
    public static bool TryFindNearestLivingPlayer(Room room, Enemy enemy,
        out RoomPlayer target, out float distance)
    {
        target = null!;
        var nearestDistanceSquared = float.MaxValue;

        foreach (var player in room.Members.Values)
        {
            if (player.IsDead)
            {
                continue;
            }

            var dx = player.PositionX - enemy.PositionX;
            var dz = player.PositionZ - enemy.PositionZ;
            var distanceSquared = dx * dx + dz * dz;
            if (distanceSquared >= nearestDistanceSquared)
            {
                continue;
            }

            nearestDistanceSquared = distanceSquared;
            target = player;
        }

        distance = target == null ? float.MaxValue : MathF.Sqrt(nearestDistanceSquared);
        return target != null;
    }
}
