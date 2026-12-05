namespace Fantasy;

/// <summary>
/// 服务端 Wave 模块：推进每个 Playing 房间的波次、清场等待和对局结束状态。
/// 它不移动敌人、不计算攻击，也不读取 Unity 的 EnemyWaveConfigSO；这些职责分别属于 Enemy 模块和客户端资源。
/// </summary>
public static class WaveSimulationRunner
{
    /// <summary>
    /// 在服务端 Enemy 固定 Tick 内推进一个房间的一小步波次逻辑。
    /// 固定 Tick 让“清场后等待几秒”在服务端拥有唯一计时来源，两个客户端不会各自提前进入下一波。
    /// </summary>
    public static void RunTick(Room room)
    {
        if (room.WaveState != Room.WavePlayingState)
        {
            return;
        }

        // 只有所有成员同时死亡才结束联机对局；单名成员死亡仍沿用已验收的 3 秒服务端复活。
        if (AreAllMembersDead(room))
        {
            Finish(room, Room.WaveDefeatState, "all members are dead");
            return;
        }

        var waveConfig = WaveConfigStore.Current;
        if (room.EnemyWaveIndex < 0 || room.EnemyWaveIndex >= waveConfig.WaveCount)
        {
            // 配置不存在不能让房间永久卡住。这里按胜利结束，因为不存在下一波敌人可生成。
            Finish(room, Room.WaveVictoryState, "no remaining wave rule");
            return;
        }

        var rule = waveConfig.GetWave(room.EnemyWaveIndex);
        if (!room.IsWaveEnded)
        {
            room.EnemyWaveElapsedTime += EnemyConstants.TickIntervalSeconds;
        }

        // 与单机 EnemyWaveSystem 一致：波次持续时间到达时，结束本波并清理仍在场上的敌人。
        // 清理动作由服务端执行，客户端下一份敌人快照自然会移除对应显示实体。
        if (!room.IsWaveEnded && rule.WaveDuration > 0f &&
            room.EnemyWaveElapsedTime >= rule.WaveDuration)
        {
            EnemySimulationRunner.ClearRoomEnemies(room);
            room.RemainingEnemiesToSpawn = 0;
            room.RemainingBossesToSpawn = 0;
            room.EnemySpawnTimer = 0f;
            room.IsWaveEnded = true;
            // 持续时间结束本身已经是正式结算点，不再额外等待“提前清场”的 2 秒。
            room.WaveSettlementDelayTimer = EnemyConstants.WaveSettlementDelay;
            Log.Info($"[Wave] Duration reached: RoomId={room.Id}, Wave={room.EnemyWaveIndex + 1}, " +
                     $"Duration={rule.WaveDuration:F1}s");

            // 单机最后一波在持续时间结束后直接进入胜利，不再等待下一波。
            if (room.EnemyWaveIndex == waveConfig.WaveCount - 1 &&
                !waveConfig.RepeatLastWave)
            {
                Finish(room, Room.WaveVictoryState, "last wave duration reached");
                return;
            }
        }

        // 还没有完成本波生成任务时，Enemy 模块只负责生成这一只。
        // 当前服务端 WaveRule 的 Count 大于 0，因此不会发生“空波次尚未开始就被判定清场”的歧义。
        if (room.RemainingEnemiesToSpawn > 0)
        {
            EnemySimulationRunner.SpawnNextEnemy(room);
            return;
        }

        if (room.RemainingBossesToSpawn > 0)
        {
            EnemySimulationRunner.SpawnNextEnemy(room);
            return;
        }

        // 本波已经全部生成但还有存活敌人时，清场等待必须归零。
        // 否则玩家杀掉最后一只前积累的等待时间会让下一波瞬间出现。
        if (room.Enemies.Count > 0)
        {
            room.EnemyWaveClearTimer = 0f;
            return;
        }

        // 敌人提前全部击杀后不要在同一个固定 Tick 立刻弹出结算面板。
        // 先把本波标记为结束并等待 2 秒，让玩家能看清清场结果；
        // 持续时间自然结束的路径会在上面把计时器直接设满，因此不会重复等待。
        if (room.WaveSettlementDelayTimer < EnemyConstants.WaveSettlementDelay)
        {
            room.IsWaveEnded = true;
            room.WaveSettlementDelayTimer += EnemyConstants.TickIntervalSeconds;
            if (room.WaveSettlementDelayTimer < EnemyConstants.WaveSettlementDelay)
            {
                return;
            }
        }

        // 属性选择和商店分别按玩家推进。没有待选属性的玩家会直接进入商店，
        // 已完成属性选择的玩家也不需要等待其他成员。
        UpgradeSettlementHelper.TryBegin(room);
        ShopSettlementHelper.TryBegin(room);
        if (room.UpgradePhase != 0 || room.ShopPhase != 0)
        {
            return;
        }

        // 普通清场和持续时间到达都会进入本波结束等待阶段。
        // 标记后客户端 HUD 会显示“波次结束”，而不是继续显示已经无意义的波次倒计时。
        room.IsWaveEnded = true;
        room.EnemyWaveClearTimer += EnemyConstants.TickIntervalSeconds;
        if (room.EnemyWaveClearTimer < rule.WaveClearDelay)
        {
            return;
        }

        Advance(room);
    }

    /// <summary>当前房间没有任何存活成员时返回 true。</summary>
    private static bool AreAllMembersDead(Room room)
    {
        if (room.Members.Count == 0)
        {
            return false;
        }

        foreach (var player in room.Members.Values)
        {
            if (!player.IsDead)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>完成清场等待后进入下一波，或根据最后一波规则结束对局。</summary>
    private static void Advance(Room room)
    {
        var nextIndex = room.EnemyWaveIndex + 1;
        var waveConfig = WaveConfigStore.Current;
        if (nextIndex >= waveConfig.WaveCount)
        {
            if (!waveConfig.RepeatLastWave)
            {
                Finish(room, Room.WaveVictoryState, "last wave cleared");
                return;
            }

            nextIndex = waveConfig.WaveCount - 1;
        }

        var nextRule = waveConfig.GetWave(nextIndex);

        // 上一波没有被拾取的奖励不能跨波次保留。
        // 掉落物属于产生它的波次，进入下一波前由服务端统一清理，
        // 随后的空掉落快照会让所有客户端移除对应的显示实体。
        EnemySimulationRunner.ClearRoomLoot(room);

        room.EnemyWaveIndex = nextIndex;
        room.RemainingEnemiesToSpawn = nextRule.EnemyCount;
        room.RemainingBossesToSpawn = nextRule.BossCount;
        room.EnemySpawnTimer = 0f;
        room.EnemyWaveElapsedTime = 0f;
        room.EnemyWaveClearTimer = 0f;
        room.WaveSettlementDelayTimer = 0f;
        room.IsWaveEnded = false;
        foreach (var player in room.Members.Values)
        {
            // 进入下一波时按结算后的最大生命值回满血。
            // 属性卡和商店道具对 MaxHp 的加成已经在前面的结算阶段完成，
            // 因此这里直接读取 player.MaxHp，就能得到最终应恢复的生命值。
            player.CurrentHp = player.MaxHp;

            // 新波次开始时清理上一波的结算状态；本波是否有属性选择由经验拾取时写入的
            // PendingUpgradeSelections 决定，不再人为给每名玩家固定一次属性选择。
            player.ResetSettlementState();
        }
        Log.Info($"[Wave] Started: RoomId={room.Id}, Wave={nextIndex + 1}, " +
                 $"EnemyCount={nextRule.EnemyCount}, BossCount={nextRule.BossCount}");
    }

    /// <summary>
    /// 写入不可逆的本局结果并清理服务端敌人。
    /// 客户端通过随后的一份空敌人快照移除显示实体，通过 Wave 快照显示胜利或失败 UI。
    /// </summary>
    private static void Finish(Room room, int state, string reason)
    {
        room.WaveState = state;
        room.EnemyWaveClearTimer = 0f;
        EnemySimulationRunner.ClearRoomEnemies(room);
        EnemySimulationRunner.ClearRoomLoot(room);
        var result = state == Room.WaveVictoryState ? "Victory" : "Defeat";
        Log.Info($"[Wave] Finished: RoomId={room.Id}, Result={result}, Reason={reason}");
    }
}
