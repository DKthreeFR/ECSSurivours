using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

#region System阶段
// 按 SO 中的波次顺序生成敌人。
[UpdateInGroup(typeof(InitializationSystemGroup))]
[UpdateBefore(typeof(BeginInitializationEntityCommandBufferSystem))]
public partial struct EnemyWaveSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
        state.RequireForUpdate<PlayerTag>();
        state.RequireForUpdate<EnemyWaveData>();
    }

    public void OnUpdate(ref SystemState state)
    {
        // 联机对局中敌人由服务端生成并通过 Enemy 快照广播。
        // NetworkPlayerIdentity 只有在服务端确认创建/加入房间后才有效；
        // 因此没有网络身份时仍然保留原有单机波次生成逻辑。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var networkIdentity) &&
            networkIdentity.IsValid)
        {
            return;
        }

        var waveEntity = SystemAPI.GetSingletonEntity<EnemyWaveData>();
        var waveData = SystemAPI.GetComponent<EnemyWaveData>(waveEntity);
        var waveState = SystemAPI.GetComponentRW<EnemyWaveState>(waveEntity);
        var waveBuffer = SystemAPI.GetBuffer<EnemyWaveDefinition>(waveEntity);
        var spawnOptionBuffer = SystemAPI.GetBuffer<EnemyWaveSpawnOption>(waveEntity);

        if (waveState.ValueRO.IsFinished || waveBuffer.IsEmpty)
        {
            return;
        }

        var currentState = waveState.ValueRO;
        if (currentState.CurrentWaveIndex < 0 ||
            currentState.CurrentWaveIndex >= waveBuffer.Length)
        {
            waveState.ValueRW.IsFinished = true;
            return;
        }

        var currentWave = waveBuffer[currentState.CurrentWaveIndex];
        if (!HasValidSpawnConfiguration(currentWave, currentState, spawnOptionBuffer, state.EntityManager))
        {
            Debug.LogWarning($"第 {currentState.CurrentWaveNumber} 波缺少有效的普通敌人或 Boss 配置。");
            waveState.ValueRW.IsFinished = true;
            return;
        }

        var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
        // 玩家复活次数耗尽后，本局已经失败；停止后续刷怪和波次推进，等待重新开始。
        if (state.EntityManager.HasComponent<PlayerGameOver>(playerEntity) &&
            state.EntityManager.IsComponentEnabled<PlayerGameOver>(playerEntity))
        {
            return;
        }

        var playerPosition = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;
        var aliveEnemyCount = 0;
        foreach (var _ in SystemAPI.Query<EnemyTag>().WithNone<CharacterDead>())
        {
            aliveEnemyCount++;
        }

        var deltaTime = SystemAPI.Time.DeltaTime;
        currentState.WaveElapsedTime += deltaTime;
        waveState.ValueRW.WaveElapsedTime = currentState.WaveElapsedTime;

        var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        // 只有本波计划的敌人全部生成后，场上敌人都被玩家击杀，且倒计时尚未结束，才允许提前结束本波。
        var clearedAfterAllEnemiesSpawned =
            !currentState.IsWaveEnded &&
            currentState.HasSpawnedAnyEnemy &&
            currentState.RemainingToSpawn <= 0 &&
            currentState.RemainingBossesToSpawn <= 0 &&
            aliveEnemyCount == 0 &&
            (currentWave.WaveDuration <= 0f ||
             currentState.WaveElapsedTime < currentWave.WaveDuration);

        if (clearedAfterAllEnemiesSpawned)
        {
            currentState.SpawnTimer = 0f;
            currentState.IsWaveEnded = true;
            waveState.ValueRW = currentState;
            Debug.Log($"第 {currentState.CurrentWaveNumber} 波敌人已全部提前击杀，本波提前结束。");
        }

        // 波次时间到后，直接清理仍存活的敌人；不启用 CharacterDead，因此不会生成经验球。
        var waveDurationReached =
            !currentState.IsWaveEnded &&
            currentWave.WaveDuration > 0f &&
            currentState.WaveElapsedTime >= currentWave.WaveDuration;

        if (waveDurationReached)
        {
            foreach (var (_, enemyEntity) in
                     SystemAPI.Query<EnemyTag>()
                         .WithNone<CharacterDead>()
                         .WithEntityAccess())
            {
                if (state.EntityManager.HasBuffer<LinkedEntityGroup>(enemyEntity))
                {
                    var linkedEntities =
                        state.EntityManager.GetBuffer<LinkedEntityGroup>(enemyEntity);
                    foreach (var linkedEntity in linkedEntities)
                    {
                        if (linkedEntity.Value != enemyEntity &&
                            state.EntityManager.Exists(linkedEntity.Value))
                        {
                            ecb.DestroyEntity(linkedEntity.Value);
                        }
                    }
                }

                ecb.DestroyEntity(enemyEntity);
            }

            currentState.RemainingToSpawn = 0;
            currentState.RemainingBossesToSpawn = 0;
            currentState.SpawnTimer = 0f;
            currentState.IsWaveEnded = true;
            waveState.ValueRW = currentState;
            Debug.Log($"第 {currentState.CurrentWaveNumber} 波持续时间到，清除场上存活敌人并结束本波。");
        }

        // 最后一波正常结束且未开启循环时，本局立刻胜利。
        // 必须在属性升级和商店等待之前处理，确保最后一波不会弹出商店。
        var isLastWaveWithoutRepeat =
            currentState.IsWaveEnded &&
            currentState.CurrentWaveIndex == waveBuffer.Length - 1 &&
            !waveData.RepeatLastWave;
        if (isLastWaveWithoutRepeat)
        {
            currentState.IsFinished = true;
            currentState.IsVictory = true;
            waveState.ValueRW = currentState;
            Debug.Log("最后一波已完成，本局胜利。");
            return;
        }

        // 当前波已经生成完，等待场上敌人清空后切换下一波。
        if (currentState.RemainingToSpawn <= 0 &&
            currentState.RemainingBossesToSpawn <= 0)
        {
          //如果场上还有敌人 则切换到下一波次的时间为0
            if (aliveEnemyCount > 0)
            {
                waveState.ValueRW.WaveClearTimer = 0f;
                return;
            }

            // 波次结束后如果还有待选择卡牌，暂停清波等待，等玩家完成全部选择后再进入下一波。
            var hasPendingCardChoice = false;
            if (state.EntityManager.HasComponent<PlayerUpgradeState>(playerEntity))
            {
                hasPendingCardChoice =
                    state.EntityManager.GetComponentData<PlayerUpgradeState>(playerEntity).PendingSelections > 0;
            }

            if (state.EntityManager.HasComponent<PlayerUpgradeChoiceState>(playerEntity))
            {
                hasPendingCardChoice |=
                    state.EntityManager.GetComponentData<PlayerUpgradeChoiceState>(playerEntity).IsWaitingForSelection;
            }

            // 商店由玩家点击 ButtonGoNext 后才允许放行本波，不能再使用固定等待时间自动切波。
            var waitingForShopConfirmation = !state.EntityManager.HasComponent<PlayerShopState>(playerEntity) ||
                !state.EntityManager.GetComponentData<PlayerShopState>(playerEntity).IsReadyToContinue;

            if (hasPendingCardChoice || waitingForShopConfirmation)
            {
                waveState.ValueRW.WaveClearTimer = currentState.WaveClearTimer;
                return;
            }

            //敌人清空 开始计时 时间一到切换到下一波（即切换到下一波的等待时间
            currentState.IsWaveEnded = true;
            waveState.ValueRW.IsWaveEnded = true;
            currentState.WaveClearTimer += deltaTime;
            if (currentState.WaveClearTimer < currentWave.WaveClearDelay)
            {
                waveState.ValueRW.WaveClearTimer = currentState.WaveClearTimer;
                return;
            }

            //如果已经到达当前波次结束时间 切换下一波
            var nextWaveIndex = currentState.CurrentWaveIndex + 1;
            if (nextWaveIndex >= waveBuffer.Length)
            {
                if (!waveData.RepeatLastWave)
                {
                    currentState.IsFinished = true;
                    currentState.IsVictory = true;
                    waveState.ValueRW = currentState;
                    Debug.Log("敌人波次已全部完成。");
                    return;
                }

                nextWaveIndex = waveBuffer.Length - 1;
            }
            //切换下一波
            currentState.CurrentWaveIndex = nextWaveIndex;
            currentState.CurrentWaveNumber++;
            currentState.RemainingToSpawn = waveBuffer[nextWaveIndex].EnemyCount;
            currentState.RemainingBossesToSpawn = waveBuffer[nextWaveIndex].BossCount;
            currentState.SpawnTimer = 0f;
            currentState.WaveClearTimer = 0f;
            currentState.WaveElapsedTime = 0f;
            currentState.HasSpawnedAnyEnemy = false;
            currentState.IsWaveEnded = false;
            waveState.ValueRW = currentState;

            // 玩家点击进入下一波后，立刻按当前最大生命值回满血。
            // 只修改生命值，不重置复活次数、无敌时间、金币或局内属性加成。
            if (state.EntityManager.HasComponent<CharacterCurrentHp>(playerEntity) &&
                state.EntityManager.HasComponent<CharacterMaxHp>(playerEntity))
            {
                var maxHp = state.EntityManager.GetComponentData<CharacterMaxHp>(playerEntity);
                state.EntityManager.SetComponentData(playerEntity, new CharacterCurrentHp
                {
                    Value = maxHp.Value,
                });
            }

            if (state.EntityManager.HasComponent<PlayerShopState>(playerEntity))
            {
                var shopState = state.EntityManager.GetComponentData<PlayerShopState>(playerEntity);
                shopState.IsOpen = false;
                shopState.IsReadyToContinue = false;
                shopState.WaveNumber = -1;
                state.EntityManager.SetComponentData(playerEntity, shopState);
            }
            Debug.Log($"敌人波次开始：第 {currentState.CurrentWaveNumber} 波，普通敌人 {currentState.RemainingToSpawn} 个，Boss {currentState.RemainingBossesToSpawn} 个");
            currentWave = waveBuffer[nextWaveIndex];
        }

        if (currentWave.MaxAliveEnemies > 0 &&
            aliveEnemyCount >= currentWave.MaxAliveEnemies)
        {
            return;
        }

        currentState = waveState.ValueRO;
        //时间一到生成一只怪物 这个是和 敌人生产间隔有关的
        currentState.SpawnTimer -= deltaTime;
        if (currentState.SpawnTimer > 0f ||
            (currentState.RemainingToSpawn <= 0 && currentState.RemainingBossesToSpawn <= 0))
        {
            waveState.ValueRW.SpawnTimer = currentState.SpawnTimer;
            return;
        }

        // 普通敌人全部生成后，才开始生成本波配置的 Boss。
        var spawningBoss = currentState.RemainingToSpawn <= 0;
        var enemyPrefab = spawningBoss
            ? currentWave.BossPrefab
            : SelectWeightedEnemyPrefab(ref currentState.Random, currentWave, spawnOptionBuffer);
        if (enemyPrefab == Entity.Null || !state.EntityManager.Exists(enemyPrefab))
        {
            Debug.LogWarning($"第 {currentState.CurrentWaveNumber} 波随机选中的敌人预制体无效。");
            currentState.IsFinished = true;
            waveState.ValueRW = currentState;
            return;
        }

        var random = currentState.Random;
        var spawnAngle = random.NextFloat(0f, math.TAU);
        currentState.Random = random;
        var spawnOffset = new float3(math.cos(spawnAngle), 0f, math.sin(spawnAngle)) * currentWave.SpawnDistance;
        var spawnPoint = playerPosition + spawnOffset;

        // 随机点可能落在障碍物或地图外；网格已准备好时投影到最近可走格。
        if (SystemAPI.TryGetSingleton<SinglePlayerAStarGridState>(out var grid) &&
            grid.IsReady && grid.Data.IsCreated)
        {
            var sourceCell = SinglePlayerAStarGridUtility.WorldToCell(grid, spawnPoint);
            if (SinglePlayerAStarGridUtility.TryFindNearestWalkable(grid, sourceCell, 8,
                    out var spawnCell))
            {
                spawnPoint = SinglePlayerAStarGridUtility.CellToWorld(grid, spawnCell);
            }
            else
            {
                // 随机点附近完全不可走时，使用玩家所在的可走格作为最后兜底。
                var playerCell = SinglePlayerAStarGridUtility.WorldToCell(grid, playerPosition);
                if (SinglePlayerAStarGridUtility.TryFindNearestWalkable(grid, playerCell, 8,
                        out var fallbackCell))
                {
                    spawnPoint = SinglePlayerAStarGridUtility.CellToWorld(grid, fallbackCell);
                    Debug.LogWarning($"第 {currentState.CurrentWaveNumber} 波生成点已回退到玩家附近可走格。 ");
                }
                else
                {
                    Debug.LogError($"第 {currentState.CurrentWaveNumber} 波找不到任何可走生成点，跳过本次生成。 ");
                    currentState.SpawnTimer = 0.5f;
                    waveState.ValueRW = currentState;
                    return;
                }
            }
        }

        if (!state.EntityManager.HasComponent<LocalTransform>(enemyPrefab))
        {
            Debug.LogWarning($"第 {currentState.CurrentWaveNumber} 波敌人预制体缺少 LocalTransform。");
            currentState.IsFinished = true;
            waveState.ValueRW = currentState;
            return;
        }

        var newEnemy = ecb.Instantiate(enemyPrefab);
        var enemyTransform = SystemAPI.GetComponent<LocalTransform>(enemyPrefab);
        enemyTransform.Position = spawnPoint;
        ecb.SetComponent(newEnemy, enemyTransform);

        if (spawningBoss)
        {
            currentState.RemainingBossesToSpawn--;
        }
        else
        {
            currentState.RemainingToSpawn--;
        }
        currentState.SpawnTimer = currentWave.SpawnInterval;
        currentState.HasSpawnedAnyEnemy = true;
        waveState.ValueRW = currentState;

        // ECB 会在本系统更新结束后的初始化阶段回放，因此这里记录的是“已提交生成”数量。
        // 通过剩余生成数反推累计数量，普通敌人和 Boss 分开显示，便于压力测试观察。
        var generatedNormalCount = math.max(0, currentWave.EnemyCount - currentState.RemainingToSpawn);
        var generatedBossCount = math.max(0, currentWave.BossCount - currentState.RemainingBossesToSpawn);
        var generatedTotalCount = generatedNormalCount + generatedBossCount;
        var plannedTotalCount = currentWave.EnemyCount + currentWave.BossCount;
        // Debug.Log($"[EnemySpawnDebug] 第 {currentState.CurrentWaveNumber} 波已提交生成 " +
        //           $"{generatedTotalCount}/{plannedTotalCount}，普通敌人 " +
        //           $"{generatedNormalCount}/{currentWave.EnemyCount}，Boss " +
        //           $"{generatedBossCount}/{currentWave.BossCount}");
    }

    // 检查当前波次剩余生成任务对应的配置是否有效。
    private static bool HasValidSpawnConfiguration(
        EnemyWaveDefinition wave,
        EnemyWaveState state,
        DynamicBuffer<EnemyWaveSpawnOption> spawnOptionBuffer,
        EntityManager entityManager)
    {
        if (state.RemainingBossesToSpawn > 0 &&
            (wave.BossPrefab == Entity.Null ||
             !entityManager.Exists(wave.BossPrefab)))
        {
            return false;
        }

        if (state.RemainingToSpawn <= 0)
        {
            return true;
        }

        if (wave.EnemyOptionStartIndex < 0 ||
            wave.EnemyOptionCount <= 0 ||
            wave.EnemyOptionStartIndex + wave.EnemyOptionCount > spawnOptionBuffer.Length)
        {
            return false;
        }

        for (var index = 0; index < wave.EnemyOptionCount; index++)
        {
            var option = spawnOptionBuffer[wave.EnemyOptionStartIndex + index];
            if (option.EnemyPrefab != Entity.Null && option.Weight > 0)
            {
                return true;
            }
        }

        return false;
    }

    // 按权重随机选择一个当前波次的敌人预制体。
    private static Entity SelectWeightedEnemyPrefab(
        ref Unity.Mathematics.Random random,
        EnemyWaveDefinition wave,
        DynamicBuffer<EnemyWaveSpawnOption> spawnOptionBuffer)
    {
        var totalWeight = 0;
        for (var index = 0; index < wave.EnemyOptionCount; index++)
        {
            var option = spawnOptionBuffer[wave.EnemyOptionStartIndex + index];
            if (option.EnemyPrefab == Entity.Null || option.Weight <= 0)
            {
                continue;
            }

            totalWeight = totalWeight > int.MaxValue - option.Weight
                ? int.MaxValue
                : totalWeight + option.Weight;
        }

        if (totalWeight <= 0)
        {
            return Entity.Null;
        }

        var roll = random.NextInt(totalWeight);
        for (var index = 0; index < wave.EnemyOptionCount; index++)
        {
            var option = spawnOptionBuffer[wave.EnemyOptionStartIndex + index];
            if (option.EnemyPrefab == Entity.Null || option.Weight <= 0)
            {
                continue;
            }

            if (roll < option.Weight)
            {
                return option.EnemyPrefab;
            }

            roll -= option.Weight;
        }

        return Entity.Null;
    }
}
#endregion
