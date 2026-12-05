using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fantasy;

/// <summary>
/// 服务端波次配置的唯一入口。
/// Luban 负责把 Excel 导出为 JSON；本类只在首次开局前读取一次，并把多张表组合成战斗代码可直接使用的规则。
/// </summary>
public static class WaveConfigStore
{
    private const string ConfigDirectoryName = "Config";
    private const string WaveFileName = "enemy_wave.json";
    private const string SpawnOptionFileName = "enemy_wave_spawn_option.json";
    private const string MatchRuleFileName = "match_rule.json";

    private static readonly object SyncRoot = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static WaveConfig? current;
    private static string? loadError;

    /// <summary>已经成功加载的只读配置。调用方应先通过 <see cref="EnsureLoaded"/> 确保加载成功。</summary>
    public static WaveConfig Current => current ?? throw new InvalidOperationException(
        "Wave configuration has not been loaded. Call WaveConfigStore.EnsureLoaded before starting a match.");

    /// <summary>
    /// 尝试从 Main 运行目录加载并校验 Luban JSON。成功后整个进程复用同一份不可变配置；
    /// 失败会记住原因，避免每个开房请求都重复读损坏文件。
    /// </summary>
    public static bool EnsureLoaded(out string error)
    {
        lock (SyncRoot)
        {
            if (current != null)
            {
                error = string.Empty;
                return true;
            }

            if (loadError != null)
            {
                error = loadError;
                return false;
            }

            try
            {
                //拿回一个完整的波次配置信息
                current = Load();
                error = string.Empty;
                Log.Info($"[WaveConfig] Loaded: Waves={current.WaveCount}, " +
                         $"RepeatLastWave={current.RepeatLastWave}, " +
                         $"Directory={GetConfigDirectory()}");
                return true;
            }
            catch (Exception exception)
            {
                loadError = exception.Message;
                error = loadError;
                Log.Error($"[WaveConfig] Load failed: {loadError}");
                return false;
            }
        }
    }

    private static WaveConfig Load()
    {
        //configDirectory指向Main下的Confif
        var configDirectory = GetConfigDirectory();
        //反序列化出EnemyWavRow数组 数组力的每个元素表示一个波次的配置
        var waveRows = ReadRows<EnemyWaveRow>(Path.Combine(configDirectory, WaveFileName));
        //反序列化出每个波次生成怪物的选择 每个序列化表示在第n个波次有第m种类型的怪物 拥有权重x
        var optionRows = ReadRows<EnemyWaveSpawnOptionRow>(Path.Combine(configDirectory, SpawnOptionFileName));
        //反序列化出波次最后规则
        var matchRules = ReadRows<MatchRuleRow>(Path.Combine(configDirectory, MatchRuleFileName));

        if (waveRows.Length == 0)
        {
            throw new InvalidOperationException("enemy_wave.json contains no wave rows.");
        }

        if (matchRules.Length != 1 || matchRules[0].Id != 1)
        {
            throw new InvalidOperationException("match_rule.json must contain exactly one row with id=1.");
        }
        
        //创建一个波次和波次信息相映射的字典
        var wavesById = new Dictionary<int, EnemyWaveRow>(waveRows.Length);
        foreach (var row in waveRows)
        {
            //判断波次合法性
            ValidateWave(row);
            //将波次id和波次信息联系起来
            if (!wavesById.TryAdd(row.Id, row))
            {
                throw new InvalidOperationException($"enemy_wave.json contains duplicate id={row.Id}.");
            }
        }
        
        //按波次id进行排序后转化为数组
        var orderedWaveRows = wavesById.Values.OrderBy(row => row.Id).ToArray();
        //判断波次和波次是否匹配 比如 第一波的id是不是1
        for (var index = 0; index < orderedWaveRows.Length; index++)
        {
            var expectedId = index + 1;
            if (orderedWaveRows[index].Id != expectedId)
            {
                throw new InvalidOperationException(
                    $"Wave ids must be continuous from 1. Expected id={expectedId}, got id={orderedWaveRows[index].Id}.");
            }
        }
        //将波次 和 波次可能生成的怪物进行匹配
        var optionsByWaveId = new Dictionary<int, List<EnemySpawnOption>>();
        var optionIds = new HashSet<int>();
        foreach (var row in optionRows.OrderBy(row => row.Id))
        {
            ValidateSpawnOption(row, wavesById, optionIds);
            if (!optionsByWaveId.TryGetValue(row.WaveId, out var options))
            {
                //如果这个波次还灭有SpawnOptionList就先创建一个
                options = new List<EnemySpawnOption>();
                optionsByWaveId.Add(row.WaveId, options);
            }
            // 给这个波次的List加入信息 List种一个元素包含这个怪物的类型以及 怪物的生成权重
            options.Add(new EnemySpawnOption(row.EnemyType, row.Weight));
        }
        //建立每个波次的总规则
        var rules = new EnemyWaveRule[orderedWaveRows.Length];
        for (var index = 0; index < orderedWaveRows.Length; index++)
        {
            var row = orderedWaveRows[index];
            //先取出该波次可能生成的怪物选择
            optionsByWaveId.TryGetValue(row.Id, out var options);
            var optionArray = options?.ToArray() ?? Array.Empty<EnemySpawnOption>();
            //如果怪物数大于0 但可生成怪物类型却是0 则这是一个错误情况
            if (row.EnemyCount > 0 && optionArray.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Wave id={row.Id} has enemy_count={row.EnemyCount}, but no spawn option.");
            }
            //配置对应波次的规则
            rules[index] = new EnemyWaveRule(
                Options: optionArray, //这个波次有哪些怪物可以生成
                EnemyCount: row.EnemyCount, //这个波次的怪物书里
                BossType: row.BossType, //这个波次的Boss类型
                BossCount: row.BossCount, //这个波次的Boss数量
                SpawnInterval: row.SpawnInterval,//这个波次的每个敌人的生成间隔
                WaveClearDelay: row.WaveClearDelay,//这个波次清0等待事件
                WaveDuration: row.WaveDuration, //这个波次持续时间
                SpawnDistance: row.SpawnDistance, //这个波次敌人生成距离玩家的距离
                MaxAliveEnemies: row.MaxAliveEnemies); //这个波次同时能存在的最大敌人数
        }
        
        //返回一个完整的波次配置信息
        return new WaveConfig(rules, matchRules[0].RepeatLastWave);
    }

    private static string GetConfigDirectory() => Path.Combine(AppContext.BaseDirectory, ConfigDirectoryName);
    
    //反序列化出波次表的内容数组
    private static T[] ReadRows<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"Required Luban config file is missing: {path}");
        }

        try
        {
            return JsonSerializer.Deserialize<T[]>(File.ReadAllText(path), JsonOptions)
                   ?? throw new InvalidOperationException($"Luban config file is empty: {path}");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Invalid JSON in {path}: {exception.Message}");
        }
    }
    
    //判断波次信息是否合法
    private static void ValidateWave(EnemyWaveRow row)
    {
        if (row.Id <= 0 || row.EnemyCount < 0 || row.BossCount < 0 ||
            (row.EnemyCount == 0 && row.BossCount == 0))
        {
            throw new InvalidOperationException($"Wave id={row.Id} has invalid enemy or boss counts.");
        }

        if (!IsKnownEnemyType(row.BossType) ||
            (row.BossCount > 0 && row.BossType != EnemyTypes.Boss) ||
            !float.IsFinite(row.SpawnInterval) || row.SpawnInterval < 0f ||
            !float.IsFinite(row.WaveClearDelay) || row.WaveClearDelay < 0f ||
            !float.IsFinite(row.WaveDuration) || row.WaveDuration < 0f ||
            !float.IsFinite(row.SpawnDistance) || row.SpawnDistance <= 0f ||
            row.MaxAliveEnemies < 0)
        {
            throw new InvalidOperationException($"Wave id={row.Id} contains an invalid field value.");
        }
    }

    private static void ValidateSpawnOption(EnemyWaveSpawnOptionRow row,
        IReadOnlyDictionary<int, EnemyWaveRow> wavesById, ISet<int> optionIds)
    {
        if (row.Id <= 0 || !optionIds.Add(row.Id))
        {
            throw new InvalidOperationException($"enemy_wave_spawn_option.json contains duplicate or invalid id={row.Id}.");
        }

        if (!wavesById.TryGetValue(row.WaveId, out var wave))
        {
            throw new InvalidOperationException($"Spawn option id={row.Id} references missing wave_id={row.WaveId}.");
        }

        if (wave.EnemyCount <= 0 || row.EnemyType is not (EnemyTypes.Normal or EnemyTypes.Ranged) || row.Weight <= 0)
        {
            throw new InvalidOperationException($"Spawn option id={row.Id} contains an invalid wave, enemy type, or weight.");
        }
    }

    private static bool IsKnownEnemyType(int enemyType) => enemyType is
        EnemyTypes.Normal or EnemyTypes.Ranged or EnemyTypes.Boss;

    private sealed class EnemyWaveRow
    {
        [JsonPropertyName("id")] public int Id { get; init; }
        [JsonPropertyName("enemy_count")] public int EnemyCount { get; init; }
        [JsonPropertyName("boss_type")] public int BossType { get; init; }
        [JsonPropertyName("boss_count")] public int BossCount { get; init; }
        [JsonPropertyName("spawn_interval")] public float SpawnInterval { get; init; }
        [JsonPropertyName("wave_clear_delay")] public float WaveClearDelay { get; init; }
        [JsonPropertyName("wave_duration")] public float WaveDuration { get; init; }
        [JsonPropertyName("spawn_distance")] public float SpawnDistance { get; init; }
        [JsonPropertyName("max_alive_enemies")] public int MaxAliveEnemies { get; init; }
    }

    private sealed class EnemyWaveSpawnOptionRow
    {
        [JsonPropertyName("id")] public int Id { get; init; }
        [JsonPropertyName("wave_id")] public int WaveId { get; init; }
        [JsonPropertyName("enemy_type")] public int EnemyType { get; init; }
        [JsonPropertyName("weight")] public int Weight { get; init; }
    }

    private sealed class MatchRuleRow
    {
        [JsonPropertyName("id")] public int Id { get; init; }
        [JsonPropertyName("repeat_last_wave")] public bool RepeatLastWave { get; init; }
    }
}

/// <summary>已经校验完成的服务端波次目录。数组不对外暴露，战斗代码只能按索引读取。</summary>
public sealed class WaveConfig
{
    private readonly EnemyWaveRule[] waves;

    public WaveConfig(EnemyWaveRule[] waves, bool repeatLastWave)
    {
        this.waves = waves;
        RepeatLastWave = repeatLastWave;
    }

    public int WaveCount => waves.Length;
    public bool RepeatLastWave { get; }
    public EnemyWaveRule GetWave(int index) => waves[index];
}

/// <summary>一波普通敌人的候选类型和生成权重。</summary>
public readonly record struct EnemySpawnOption(int Type, int Weight);

/// <summary>一波敌人的完整服务端生成规则。</summary>
public readonly record struct EnemyWaveRule(
    EnemySpawnOption[] Options,
    int EnemyCount,
    int BossType,
    int BossCount,
    float SpawnInterval,
    float WaveClearDelay,
    float WaveDuration,
    float SpawnDistance,
    int MaxAliveEnemies);
