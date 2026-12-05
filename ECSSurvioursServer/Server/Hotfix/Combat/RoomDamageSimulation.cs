namespace Fantasy;

/// <summary>
/// 命中阶段只累计伤害；统一时钟在所有命中收集完毕后结算，再推进波次和广播快照。
/// 当前只有正数扣血，按目标累计总量即可保留同一 Tick 的全部有效命中。
/// </summary>
public static class RoomDamageSimulation
{
    public static bool IsCombatActive(Room room) =>
        room.State == Room.PlayingState &&
        room.WaveState == Room.WavePlayingState && !room.IsWaveEnded;

    public static bool QueueEnemyDamage(Room room, long enemyId, int damage)
    {
        if (!IsCombatActive(room) || damage <= 0 ||
            !room.Enemies.TryGetValue(enemyId, out var enemy) || enemy.CurrentHp <= 0)
        {
            return false;
        }

        Accumulate(room.PendingEnemyDamage, enemyId, damage);
        return true;
    }

    public static void QueuePlayerDamage(Room room, long playerId, float damage)
    {
        if (!IsCombatActive(room) || !float.IsFinite(damage) || damage <= 0f ||
            !room.Members.TryGetValue(playerId, out var player) || player.IsDead || player.CurrentHp <= 0)
        {
            return;
        }

        // 保持原有规则：每次命中的浮点伤害先四舍五入，再参与本 Tick 累计。
        var amount = (int)Math.Min(int.MaxValue, Math.Round((double)damage));
        if (amount > 0)
        {
            Accumulate(room.PendingPlayerDamage, playerId, amount);
        }
    }

    public static void ResolvePlayingRooms(RoomManagerComponent roomManager, long serverTick)
    {
        foreach (var room in roomManager.Rooms.Values)
        {
            Resolve(room, serverTick);
        }
    }

    public static void Resolve(Room room, long serverTick = 0)
    {
        if (IsCombatActive(room))
        {
            foreach (var (enemyId, damage) in room.PendingEnemyDamage)
            {
                if (!room.Enemies.TryGetValue(enemyId, out var enemy) || enemy.CurrentHp <= 0)
                {
                    continue;
                }

                enemy.CurrentHp = Math.Max(0, enemy.CurrentHp - damage);
                room.ResolvedDamageNumberTargets.Add(enemyId);
                if (enemy.CurrentHp > 0)
                {
                    continue;
                }

                // 每个目标只结算一次，致死的多次命中也只生成一份掉落和击杀事件。
                LootDropHelper.SpawnForEnemy(room, enemy);
                room.PendingKilledEnemyIds.Add(enemyId);
                EnemyNavigationSimulation.Remove(enemyId);
                room.Enemies.Remove(enemyId);
                enemy.Dispose();
            }

            foreach (var (playerId, damage) in room.PendingPlayerDamage)
            {
                if (!room.Members.TryGetValue(playerId, out var player) || player.IsDead)
                {
                    continue;
                }

                player.CurrentHp = Math.Max(0, player.CurrentHp - damage);
                if (player.CurrentHp > 0)
                {
                    continue;
                }

                player.IsDead = true;
                player.RespawnTicksRemaining = (int)MathF.Ceiling(
                    PlayerHealthConstants.RespawnDelaySeconds / MovementConstants.TickDeltaTime);
                player.InputMoveX = 0f;
                player.InputMoveZ = 0f;
            }

            DamageResultBroadcastHelper.Send(room, serverTick);
        }

        // 结束、换波或重开时也不能留下待结算的旧伤害。
        Clear(room);
    }

    public static void Clear(Room room)
    {
        room.PendingEnemyDamage.Clear();
        room.PendingPlayerDamage.Clear();
        room.PendingDamageNumbers.Clear();
        room.ResolvedDamageNumberTargets.Clear();
    }

    private static void Accumulate(Dictionary<long, int> buffer, long targetId, int damage)
    {
        buffer.TryGetValue(targetId, out var pending);
        buffer[targetId] = (int)Math.Min(int.MaxValue, (long)pending + damage);
    }
}
