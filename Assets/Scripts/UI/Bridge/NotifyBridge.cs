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
    private bool queryCreated;
    private int lastShownWaveNumber = -1;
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

        if (waveQuery.TryGetSingletonEntity<EnemyWaveData>(out var waveEntity))
        {
            var entityManager = world.EntityManager;
            if (entityManager.HasComponent<EnemyWaveState>(waveEntity) &&
                entityManager.HasBuffer<EnemyWaveDefinition>(waveEntity))
            {
                var waveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
                var waveBuffer = entityManager.GetBuffer<EnemyWaveDefinition>(waveEntity);

                // 初始波次和后续切波都会进入这里，但同一个波次只触发一次。
                if (!waveState.IsFinished &&
                    waveState.CurrentWaveNumber > 0 &&
                    waveState.CurrentWaveNumber != lastShownWaveNumber)
                {
                    var hasBoss = waveState.CurrentWaveIndex >= 0 &&
                                  waveState.CurrentWaveIndex < waveBuffer.Length &&
                                  waveBuffer[waveState.CurrentWaveIndex].BossCount > 0;

                    var message = hasBoss
                        ? $"第{waveState.CurrentWaveNumber}波次开始\n高危Boss出现"
                        : $"第{waveState.CurrentWaveNumber}波次开始";

                    viewModel.Show(message);
                    notificationRemainingTime = NotificationDuration;
                    lastShownWaveNumber = waveState.CurrentWaveNumber;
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

    private bool TryInitializeQuery()
    {
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            queryCreated = false;
            lastShownWaveNumber = -1;
        }

        if (world == null || !world.IsCreated)
        {
            return false;
        }

        if (!queryCreated)
        {
            waveQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<EnemyWaveData>());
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
        }

        queryCreated = false;
    }
}
