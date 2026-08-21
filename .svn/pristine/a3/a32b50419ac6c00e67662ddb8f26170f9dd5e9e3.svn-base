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
        var foundAliveBoss = false;
        var bossEntities = bossQuery.ToEntityArray(Allocator.Temp);

        try
        {
            // 当前 UI 展示第一只存活 Boss；BossCount 大于 1 时仍可继续扩展为多 Boss 列表。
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
                foundAliveBoss = true;
                break;
            }
        }
        finally
        {
            bossEntities.Dispose();
        }

        if (!foundAliveBoss)
        {
            // CharacterDead 是可启用组件；已死亡 Boss 会被 Exclude 查询排除。
            viewModel.HideBoss();
        }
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
        }

        queryCreated = false;
    }
}
