using System;
using System.Collections.Generic;
using UnityEngine;

// Inspector 中可编辑的单波次配置。
[Serializable]
public class EnemyWaveEnemyOption
{
    [Header("敌人预制体")]
    public GameObject EnemyPrefab;

    [Header("生成权重")]
    [Min(1)] public int Weight = 1;
}

[Serializable]
public class EnemyWaveEntry
{
    [Header("本波敌人类型及权重")]
    public List<EnemyWaveEnemyOption> EnemyOptions = new List<EnemyWaveEnemyOption>();

    [Header("本波敌人数量")]
    [Min(0)] public int EnemyCount = 5;

    [Header("本波 Boss 预制体，可不配置")]
    public GameObject BossPrefab;

    [Header("本波 Boss 生成数量")]
    [Min(0)] public int BossCount = 0;

    [Header("敌人生成间隔")]
    [Min(0.01f)] public float SpawnInterval = 1f;

    [Header("清空本波后的等待时间")]
    [Min(0f)] public float WaveClearDelay = 3f;

    [Header("本波持续时间，0 表示不限制")]
    [Min(0f)] public float WaveDuration = 40f;

    [Header("敌人生成距离")]
    [Min(0f)] public float SpawnDistance = 20f;

    [Header("场上敌人上限，0 表示不限制")]
    [Min(0)] public int MaxAliveEnemies = 50;
}

// 一个 SO 文件包含整场对局的所有波次配置。
[CreateAssetMenu(fileName = "EnemyWaveConfig", menuName = "幸存者/敌人波次配置")]
public class EnemyWaveConfigSO : ScriptableObject
{
    [Header("波次列表")]
    public List<EnemyWaveEntry> Waves = new List<EnemyWaveEntry>();

    [Header("最后一波结束后是否重复最后一波")]
    public bool RepeatLastWave = true;
}
