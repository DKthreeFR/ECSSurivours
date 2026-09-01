using Unity.Entities;
using UnityEngine;

// WaveStatus 的 ECS-to-UI Bridge。
// Bridge 读取波次实体和场上敌人数量，再转换成 WaveStatusViewModel。
// View 不直接依赖 EntityManager，避免 UI 层承担游戏状态查询职责。
public sealed class WaveStatusBridge : MonoBehaviour
{
    [SerializeField] private WaveStatusView view;

    private WaveStatusViewModel viewModel;
    private World world;
    private EntityQuery waveQuery;
    private EntityQuery aliveEnemyQuery;
    private EntityQuery networkWaveQuery;
    private bool queriesCreated;

    private void Awake()
    {
        view ??= GetComponent<WaveStatusView>();
        viewModel = new WaveStatusViewModel();
        view?.Bind(viewModel);
    }

    private void Update()
    {
        if (!TryInitializeQueries())
        {
            return;
        }

        // 联机时 Wave 状态由服务端广播。不能继续读取本地 EnemyWaveState，
        // 因为它只保留单机 SO 的初始配置，两个客户端会显示错误进度。
        if (networkWaveQuery.TryGetSingletonEntity<NetworkWaveState>(out var networkWaveEntity))
        {
            var networkWave = world.EntityManager.GetComponentData<NetworkWaveState>(networkWaveEntity);
            if (networkWave.IsValid)
            {
                viewModel.SetState(
                    networkWave.CurrentWaveNumber,
                    networkWave.RemainingEnemies,
                    networkWave.RemainingSeconds,
                    networkWave.RemainingSeconds > 0 && !networkWave.IsWaveEnded &&
                    networkWave.WaveState == 0,
                    networkWave.IsWaveEnded,
                    networkWave.WaveState != 0);
                return;
            }
        }

        // 波次实体由 SubScene 烘焙和加载决定，尚未出现时等待下一帧。
        if (!waveQuery.TryGetSingletonEntity<EnemyWaveData>(out var waveEntity))
        {
            return;
        }

        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<EnemyWaveState>(waveEntity) ||
            !entityManager.HasBuffer<EnemyWaveDefinition>(waveEntity))
        {
            return;
        }

        var waveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
        var waveBuffer = entityManager.GetBuffer<EnemyWaveDefinition>(waveEntity);
        var remainingEnemies = waveState.RemainingToSpawn +
                                waveState.RemainingBossesToSpawn +
                                aliveEnemyQuery.CalculateEntityCount();

        var hasWaveTimer = false;
        var remainingSeconds = 0;
        if (waveState.CurrentWaveIndex >= 0 &&
            waveState.CurrentWaveIndex < waveBuffer.Length)
        {
            var waveDuration = waveBuffer[waveState.CurrentWaveIndex].WaveDuration;
            hasWaveTimer = waveDuration > 0f &&
                           !waveState.IsWaveEnded &&
                           !waveState.IsFinished;
            if (hasWaveTimer)
            {
                // 向上取整，避免 39.8 秒直接显示为 39 秒。
                remainingSeconds = Mathf.CeilToInt(
                    Mathf.Max(0f, waveDuration - waveState.WaveElapsedTime));
            }
        }

        viewModel.SetState(
            waveState.CurrentWaveNumber,
            remainingEnemies,
            remainingSeconds,
            hasWaveTimer,
            waveState.IsWaveEnded,
            waveState.IsFinished);
    }

    private bool TryInitializeQueries()
    {
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            queriesCreated = false;
        }

        if (world == null || !world.IsCreated)
        {
            return false;
        }

        if (!queriesCreated)
        {
            waveQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<EnemyWaveData>());
            aliveEnemyQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<EnemyTag>(),
                ComponentType.Exclude<CharacterDead>());
            networkWaveQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<NetworkWaveState>());
            queriesCreated = true;
        }

        return true;
    }

    private void OnDestroy()
    {
        view?.Unbind();
        viewModel?.Dispose();

        // Play Mode 停止时，Entities World 可能先于 MonoBehaviour 销毁。
        // World 已经释放后不能再次 Dispose 查询，否则会访问已清理的内部 HashMap。
        if (queriesCreated && world != null && world.IsCreated)
        {
            waveQuery.Dispose();
            aliveEnemyQuery.Dispose();
            networkWaveQuery.Dispose();
        }

        // 无论查询由我们释放还是由 World 统一回收，都不再保留“已创建”状态。
        queriesCreated = false;
    }
}
