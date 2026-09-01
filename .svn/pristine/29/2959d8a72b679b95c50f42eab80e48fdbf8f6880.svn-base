using Unity.Entities;
using UnityEngine;

// NotifyView 的 ECS-to-UI Bridge。
// 只在 CurrentWaveNumber 发生变化时创建一次波次开始通知，避免每帧重复弹出。
public sealed class NotifyBridge : MonoBehaviour
{
    private const float NotificationDuration = 2f;

    [SerializeField] private NotifyView view;

    private NotifyViewModel viewModel;
    private World world;
    private EntityQuery waveQuery;
    private EntityQuery networkWaveQuery;
    private bool queryCreated;
    private int lastShownWaveNumber = -1;
    private long lastShownRoomId;
    private float notificationRemainingTime;

    private void Awake()
    {
        view ??= GetComponent<NotifyView>();
        viewModel = new NotifyViewModel();
        view?.Bind(viewModel);
    }

    private void Update()
    {
        if (!TryInitializeQuery())
        {
            return;
        }

        var entityManager = world.EntityManager;

        // 联机时服务端才是波次的唯一决定者。NetworkWaveState 是网络桥接层
        // 写入 ECS 的快照，因此通知不能继续只监听单机 EnemyWaveState。
        var hasValidNetworkWave = false;
        if (networkWaveQuery.TryGetSingletonEntity<NetworkWaveState>(out var networkWaveEntity))
        {
            var networkWave = entityManager.GetComponentData<NetworkWaveState>(networkWaveEntity);
            if (networkWave.IsValid)
            {
                hasValidNetworkWave = true;
                if (networkWave.RoomId != lastShownRoomId)
                {
                    lastShownRoomId = networkWave.RoomId;
                    lastShownWaveNumber = -1;
                }

                if (!networkWave.IsWaveEnded &&
                    networkWave.WaveState == 0 &&
                    networkWave.CurrentWaveNumber > 0)
                {
                    ShowWaveNotification(networkWave.RoomId, networkWave.CurrentWaveNumber, networkWave.HasBoss);
                }
            }
        }

        // 网络状态不存在或尚未有效时，继续走原有单机波次逻辑。
        if (!hasValidNetworkWave && waveQuery.TryGetSingletonEntity<EnemyWaveData>(out var waveEntity))
        {
            if (entityManager.HasComponent<EnemyWaveState>(waveEntity) &&
                entityManager.HasBuffer<EnemyWaveDefinition>(waveEntity))
            {
                var waveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
                var waveBuffer = entityManager.GetBuffer<EnemyWaveDefinition>(waveEntity);

                // 初始波次和后续切波都会进入这里，但同一个波次只触发一次。
                if (!waveState.IsFinished &&
                    waveState.CurrentWaveNumber > 0)
                {
                    var hasBoss = waveState.CurrentWaveIndex >= 0 &&
                                  waveState.CurrentWaveIndex < waveBuffer.Length &&
                                  waveBuffer[waveState.CurrentWaveIndex].BossCount > 0;
                    ShowWaveNotification(0, waveState.CurrentWaveNumber, hasBoss);
                }
            }
        }

        if (viewModel.IsVisible)
        {
            notificationRemainingTime -= Time.deltaTime;
            if (notificationRemainingTime <= 0f)
            {
                viewModel.HideNotification();
            }
        }
    }

    /// <summary>
    /// 显示一次波次开始通知，并按房间和波次去重。
    /// 联机和单机都走这里，避免两套逻辑分别维护提示文本和计时器。
    /// </summary>
    private void ShowWaveNotification(long roomId, int waveNumber, bool hasBoss)
    {
        if (roomId != lastShownRoomId)
        {
            lastShownRoomId = roomId;
            lastShownWaveNumber = -1;
        }

        if (waveNumber <= 0 || waveNumber == lastShownWaveNumber)
        {
            return;
        }

        var message = hasBoss
            ? $"第{waveNumber}波次开始\n高危Boss出现"
            : $"第{waveNumber}波次开始";
        viewModel.Show(message);
        notificationRemainingTime = NotificationDuration;
        lastShownWaveNumber = waveNumber;
    }

    private bool TryInitializeQuery()
    {
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            queryCreated = false;
            lastShownWaveNumber = -1;
            lastShownRoomId = 0;
        }

        if (world == null || !world.IsCreated)
        {
            return false;
        }

        if (!queryCreated)
        {
            waveQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<EnemyWaveData>());
            networkWaveQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<NetworkWaveState>());
            queryCreated = true;
        }

        return true;
    }

    private void OnDestroy()
    {
        view?.Unbind();
        viewModel?.Dispose();

        // World 可能先于 MonoBehaviour 销毁，只有 World 仍存在时才能主动释放查询。
        if (queryCreated && world != null && world.IsCreated)
        {
            waveQuery.Dispose();
            networkWaveQuery.Dispose();
        }

        queryCreated = false;
    }
}
