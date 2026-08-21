using Unity.Entities;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

#region 组件
// 烘焙后的单波次配置。
public struct EnemyWaveDefinition : IBufferElementData
{
    // 当前波次在 EnemyWaveSpawnOption Buffer 中的连续区间。
    public int EnemyOptionStartIndex;
    public int EnemyOptionCount;
    public int EnemyCount;
    public Entity BossPrefab;
    public int BossCount;
    public float SpawnInterval;
    public float WaveClearDelay;
    // 本波持续时间，0 表示不限制持续时间。
    public float WaveDuration;
    public float SpawnDistance;
    public int MaxAliveEnemies;
}

// 单个波次的敌人候选项。
// 同一波次的候选项会连续写入 Buffer，由权重决定每次生成时被选中的概率。
public struct EnemyWaveSpawnOption : IBufferElementData
{
    public Entity EnemyPrefab;
    public int Weight;
}

// 波次系统的全局配置标记。
public struct EnemyWaveData : IComponentData
{
    public bool RepeatLastWave;
    public uint RandomSeed;
}

// 波次系统的运行时状态。
public struct EnemyWaveState : IComponentData
{
    public int CurrentWaveIndex;
    public int CurrentWaveNumber;
    public int RemainingToSpawn;
    public int RemainingBossesToSpawn;
    public float SpawnTimer;
    public float WaveClearTimer;
    public float WaveElapsedTime;
    public bool HasSpawnedAnyEnemy;
    public bool IsWaveEnded;
    public bool IsFinished;
    // 只有正常完成最后一波且未开启循环时才为 true。
    // 配置错误等异常结束不会被视为胜利。
    public bool IsVictory;
    public Random Random;
}
#endregion
