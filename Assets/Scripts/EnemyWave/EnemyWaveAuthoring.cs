using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

#region Baker阶段
// 将波次 SO 烘焙成 ECS 组件和 Buffer。
public class EnemyWaveAuthoring : MonoBehaviour
{
    [Header("波次配置")]
    public EnemyWaveConfigSO WaveConfig;

    [Header("随机种子")]
    public uint RandomSeed = 1;

    private class Baker : Baker<EnemyWaveAuthoring>
    {
        public override void Bake(EnemyWaveAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.None);
            var waveBuffer = AddBuffer<EnemyWaveDefinition>(entity);
            var spawnOptionBuffer = AddBuffer<EnemyWaveSpawnOption>(entity);
            var networkPrefabBuffer = AddBuffer<NetworkEnemyPrefabReference>(entity);
            var lootPrefabBuffer = AddBuffer<NetworkLootPrefabReference>(entity);
            var repeatLastWave = authoring.WaveConfig != null && authoring.WaveConfig.RepeatLastWave;

            if (authoring.WaveConfig != null)
            {
                foreach (var wave in authoring.WaveConfig.Waves)
                {
                    if (wave == null)
                    {
                        continue;
                    }

                    var optionStartIndex = spawnOptionBuffer.Length;
                    var validOptionCount = 0;

                    // 新配置：一个波次可以拥有多个敌人预制体，每个预制体有独立权重。
                    if (wave.EnemyOptions != null)
                    {
                        foreach (var option in wave.EnemyOptions)
                        {
                            if (option == null || option.EnemyPrefab == null)
                            {
                                continue;
                            }

                            spawnOptionBuffer.Add(new EnemyWaveSpawnOption
                            {
                                EnemyPrefab = GetEntity(option.EnemyPrefab, TransformUsageFlags.Dynamic),
                                Weight = math.max(1, option.Weight),
                            });
                            AddNetworkPrefab(networkPrefabBuffer, option.EnemyPrefab);
                            AddLootPrefab(lootPrefabBuffer, option.EnemyPrefab);
                            validOptionCount++;
                        }
                    }

                    var bossPrefab = wave.BossPrefab == null
                        ? Entity.Null
                        : GetEntity(wave.BossPrefab, TransformUsageFlags.Dynamic);

                    AddNetworkPrefab(networkPrefabBuffer, wave.BossPrefab);
                    AddLootPrefab(lootPrefabBuffer, wave.BossPrefab);

                  //Buffer配置每波次的敌人信息和波次内容配置
                    waveBuffer.Add(new EnemyWaveDefinition
                    {
                        EnemyOptionStartIndex = optionStartIndex,
                        EnemyOptionCount = validOptionCount,
                        EnemyCount = math.max(0, wave.EnemyCount),
                        BossPrefab = bossPrefab,
                        BossCount = math.max(0, wave.BossCount),
                        SpawnInterval = math.max(0.01f, wave.SpawnInterval),
                        WaveClearDelay = math.max(0f, wave.WaveClearDelay),
                        WaveDuration = math.max(0f, wave.WaveDuration),
                        SpawnDistance = math.max(0f, wave.SpawnDistance),
                        MaxAliveEnemies = math.max(0, wave.MaxAliveEnemies),
                });
            }
            }

            var randomSeed = authoring.RandomSeed == 0 ? 1u : authoring.RandomSeed;
            var firstWaveEnemyCount = waveBuffer.Length > 0
                ? waveBuffer[0].EnemyCount
                : 0;
            var firstWaveBossCount = waveBuffer.Length > 0
                ? waveBuffer[0].BossCount
                : 0;

            AddComponent(entity, new EnemyWaveData
            {
                RepeatLastWave = repeatLastWave,
                RandomSeed = randomSeed,
            });

            //初始化波次信息
            AddComponent(entity, new EnemyWaveState
            {
                CurrentWaveIndex = 0,
                CurrentWaveNumber = waveBuffer.Length > 0 ? 1 : 0,
                RemainingToSpawn = firstWaveEnemyCount,
                RemainingBossesToSpawn = firstWaveBossCount,
                SpawnTimer = 0f,
                WaveClearTimer = 0f,
                WaveElapsedTime = 0f,
                HasSpawnedAnyEnemy = false,
                IsWaveEnded = false,
                IsFinished = waveBuffer.Length == 0,
                IsVictory = false,
                Random = Random.CreateFromIndex(randomSeed),
            });
        }

        /// <summary>
        /// 把敌人预制体加入联机注册表；同一个预制体只登记一次。
        /// 类型由预制体上的 Authoring 组件推导，服务端只发送整数类型，不依赖 Unity 资源路径。
        /// </summary>
        private void AddNetworkPrefab(
            DynamicBuffer<NetworkEnemyPrefabReference> buffer,
            GameObject prefab)
        {
            if (prefab == null)
            {
                return;
            }

            var enemyType = GetEnemyType(prefab);
            for (var index = 0; index < buffer.Length; index++)
            {
                if (buffer[index].EnemyType == enemyType)
                {
                    return;
                }
            }

            buffer.Add(new NetworkEnemyPrefabReference
            {
                EnemyType = enemyType,
                Prefab = GetEntity(prefab, TransformUsageFlags.Dynamic),
            });
        }

        private static int GetEnemyType(GameObject prefab)
        {
            if (prefab.GetComponent<BossOneAuthoring>() != null)
            {
                return NetworkEnemyTypes.Boss;
            }

            if (prefab.GetComponent<YuanChengEnemyAuthoring>() != null)
            {
                return NetworkEnemyTypes.Ranged;
            }

            return NetworkEnemyTypes.Normal;
        }

        /// <summary>
        /// 把敌人预制体上配置的经验球和金币球引用烘焙到独立注册表。
        /// 掉落显示不再依赖场上是否还存在对应敌人。
        /// </summary>
        private void AddLootPrefab(DynamicBuffer<NetworkLootPrefabReference> buffer, GameObject enemyPrefab)
        {
            if (enemyPrefab == null)
            {
                return;
            }

            var drop = enemyPrefab.GetComponent<ExperienceAndGoldAuthoring>();
            if (drop == null)
            {
                return;
            }

            var enemyType = GetEnemyType(enemyPrefab);
            for (var index = 0; index < buffer.Length; index++)
            {
                if (buffer[index].EnemyType == enemyType)
                {
                    return;
                }
            }

            buffer.Add(new NetworkLootPrefabReference
            {
                EnemyType = enemyType,
                ExperiencePrefab = drop.ExpBallPrefab == null
                    ? Entity.Null
                    : GetEntity(drop.ExpBallPrefab, TransformUsageFlags.Dynamic),
                GoldPrefab = drop.GoldCoinPrefab == null
                    ? Entity.Null
                    : GetEntity(drop.GoldCoinPrefab, TransformUsageFlags.Dynamic)
            });
        }
    }
}
#endregion
