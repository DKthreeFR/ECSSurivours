using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 将服务端 Enemy 实体转换成客户端可以读取的纯数据快照。
/// </summary>
public static class EnemySnapshotBroadcastHelper
{
    /// <summary>向一个 Playing 房间的所有成员发送当前敌人快照。</summary>
    public static void Broadcast(Room room, long serverTick)
    {
        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_EnemySnapshotMessage.Create();
            message.RoomId = room.Id;
            message.ServerTick = serverTick;

            foreach (var enemy in room.Enemies.Values)
            {
                message.Enemies.Add(CreateState(enemy));
            }

            foreach (var projectile in room.EnemyProjectiles.Values)
            {
                message.Projectiles.Add(CreateProjectileState(projectile));
            }

            foreach (var killedEnemyId in room.PendingKilledEnemyIds)
            {
                message.KilledEnemyIds.Add(killedEnemyId);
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

        room.PendingKilledEnemyIds.Clear();
    }

    /// <summary>把服务端 Enemy 实体复制成对象池消息中的一个状态项。</summary>
    private static EnemyState CreateState(Enemy enemy)
    {
        var state = EnemyState.Create();
        state.EnemyId = enemy.Id;
        state.EnemyType = enemy.TypeId;
        state.PositionX = enemy.PositionX;
        state.PositionY = enemy.PositionY;
        state.PositionZ = enemy.PositionZ;
        state.RotationY = enemy.RotationY;
        state.MaxHp = enemy.MaxHp;
        state.CurrentHp = enemy.CurrentHp;
        // 只同步服务端当前剩余的 A* 节点，客户端用它绘制预测轨迹。
        if (EnemyConstants.UseAStar && NavigationGridStore.Current != null &&
            EnemyNavigationSimulation.TryGetRemainingPath(enemy.Id, out var path, out var startIndex))
        {
            var count = Math.Min(path.Count - startIndex, EnemyConstants.AStarMaxBroadcastPathNodes);
            for (var index = 0; index < count; index++)
            {
                var cell = path[startIndex + index];
                var node = NavigationGridStore.Current.CellToWorld(cell.X, cell.Z);
                var pathNode = EnemyPathNode.Create();
                pathNode.PositionX = node.X;
                pathNode.PositionY = node.Y;
                pathNode.PositionZ = node.Z;
                state.Path.Add(pathNode);
            }
        }

        return state;
    }

    /// <summary>把服务端敌人投射物复制成客户端可读取的纯值状态。</summary>
    private static EnemyProjectileState CreateProjectileState(EnemyProjectile projectile)
    {
        var state = EnemyProjectileState.Create();
        state.ProjectileId = projectile.Id;
        state.SourceEnemyId = projectile.SourceEnemyId;
        state.PositionX = projectile.PositionX;
        state.PositionY = 0f;
        state.PositionZ = projectile.PositionZ;
        state.VelocityX = projectile.VelocityX;
        state.VelocityZ = projectile.VelocityZ;
        return state;
    }
}
