using Unity.Collections;
using Unity.Entities;
using UnityEngine;

// BossStatus 的 ECS-to-UI Bridge。
// Bridge 负责查询存活 Boss，并把 BossOneData、当前生命和最大生命转换给 ViewModel。
public sealed class BossStatusBridge : MonoBehaviour
{
    [SerializeField] private BossStatusView view;

    private BossStatusViewModel viewModel;
    private World world;
    private EntityQuery bossQuery;
    private EntityQuery networkBossQuery;
    private bool queryCreated;

    private void Awake()
    {
        view ??= GetComponent<BossStatusView>();
        viewModel = new BossStatusViewModel();
        view?.Bind(viewModel);
    }

    private void Update()
    {
        if (!TryInitializeQuery())
        {
            // World 尚未创建或正在切换时，不能保留上一只 Boss 的旧血条。
            viewModel?.HideBoss();
            return;
        }

        var entityManager = world.EntityManager;
        var foundAliveBoss = TryShowNetworkBoss(entityManager);
        if (!foundAliveBoss)
        {
            foundAliveBoss = TryShowSinglePlayerBoss(entityManager);
        }

        if (!foundAliveBoss)
        {
            viewModel.HideBoss();
        }
    }

    /// <summary>
    /// 显示由联机快照创建的 Boss。
    /// 联机 Boss 使用 NetworkEnemyHealth 保存服务端权威血量，不能读取单机血量组件。
    /// </summary>
    private bool TryShowNetworkBoss(EntityManager entityManager)
    {
        var bossEntities = networkBossQuery.ToEntityArray(Allocator.Temp);
        try
        {
            foreach (var bossEntity in bossEntities)
            {
                if (!entityManager.Exists(bossEntity))
                {
                    continue;
                }

                var identity = entityManager.GetComponentData<NetworkEnemyIdentity>(bossEntity);
                var health = entityManager.GetComponentData<NetworkEnemyHealth>(bossEntity);
                if (identity.EnemyType != NetworkEnemyTypes.Boss || health.CurrentHp <= 0)
                {
                    continue;
                }

                var bossData = entityManager.GetComponentData<BossOneData>(bossEntity);
                viewModel.ShowBoss(bossData.BossName.ToString(), health.CurrentHp, health.MaxHp);
                return true;
            }
        }
        finally
        {
            bossEntities.Dispose();
        }

        return false;
    }

    /// <summary>
    /// 显示单机 ECS 中的 Boss，保留原有 CharacterCurrentHp 血量来源。
    /// </summary>
    private bool TryShowSinglePlayerBoss(EntityManager entityManager)
    {
        var bossEntities = bossQuery.ToEntityArray(Allocator.Temp);
        try
        {
            foreach (var bossEntity in bossEntities)
            {
                if (!entityManager.Exists(bossEntity))
                {
                    continue;
                }

                var bossData = entityManager.GetComponentData<BossOneData>(bossEntity);
                var currentHp = entityManager.GetComponentData<CharacterCurrentHp>(bossEntity);
                var maxHp = entityManager.GetComponentData<CharacterMaxHp>(bossEntity);

                viewModel.ShowBoss(bossData.BossName.ToString(), currentHp.Value, maxHp.Value);
                return true;
            }
        }
        finally
        {
            bossEntities.Dispose();
        }

        return false;
    }

    private bool TryInitializeQuery()
    {
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            queryCreated = false;
        }

        if (world == null || !world.IsCreated)
        {
            return false;
        }

        if (!queryCreated)
        {
            bossQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<BossOneData>(),
                ComponentType.ReadOnly<EnemyTag>(),
                ComponentType.ReadOnly<CharacterCurrentHp>(),
                ComponentType.ReadOnly<CharacterMaxHp>(),
                ComponentType.Exclude<CharacterDead>());
            networkBossQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<BossOneData>(),
                ComponentType.ReadOnly<NetworkEnemyTag>(),
                ComponentType.ReadOnly<NetworkEnemyIdentity>(),
                ComponentType.ReadOnly<NetworkEnemyHealth>());
            queryCreated = true;
        }

        return true;
    }

    private void OnDestroy()
    {
        view?.Unbind();
        viewModel?.Dispose();

        // World 可能先于 MonoBehaviour 销毁，只有仍存活时才能主动释放查询。
        if (queryCreated && world != null && world.IsCreated)
        {
            bossQuery.Dispose();
            networkBossQuery.Dispose();
        }

        queryCreated = false;
    }
}
