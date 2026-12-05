using Fantasy.Network;
using System;

namespace Fantasy;

/// <summary>把服务端 Room 中的 Wave 状态转换为客户端可显示的纯值快照。</summary>
public static class WaveStateBroadcastHelper
{
    /// <summary>向一个 Playing 房间的所有有效连接广播当前 Wave 状态。</summary>
    public static void Broadcast(Room room, long serverTick)
    {
        var remainingEnemies = room.RemainingEnemiesToSpawn + room.RemainingBossesToSpawn + room.Enemies.Count;
        var waveConfig = WaveConfigStore.Current;
        var hasWaveRule = room.EnemyWaveIndex >= 0 &&
                          room.EnemyWaveIndex < waveConfig.WaveCount;
        var waveRule = hasWaveRule ? waveConfig.GetWave(room.EnemyWaveIndex) : default;

        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_WaveStateMessage.Create();
            message.RoomId = room.Id;
            message.ServerTick = serverTick;
            message.WaveState = room.WaveState;
            message.CurrentWaveNumber = room.EnemyWaveIndex + 1;
            message.RemainingEnemies = remainingEnemies;
            message.RemainingSeconds = hasWaveRule && waveRule.WaveDuration > 0f && !room.IsWaveEnded
                ? Math.Max(0, (int)MathF.Ceiling(waveRule.WaveDuration - room.EnemyWaveElapsedTime))
                : 0;
            message.IsWaveEnded = room.IsWaveEnded;
            message.HasBoss = hasWaveRule && waveRule.BossCount > 0;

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
}
