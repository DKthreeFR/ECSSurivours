using Unity.Entities;
using UnityEngine;

// PlayerStatus 的 ECS-to-UI Bridge。
// Bridge 负责读取玩家实体的权威运行时数据，再转换为 PlayerStatusViewModel。
// View 本身不持有 EntityManager，也不直接查询 ECS。
public sealed class PlayerStatusBridge : MonoBehaviour
{
    [SerializeField] private PlayerStatusView view;

    private PlayerStatusViewModel viewModel;
    private World world;
    private EntityQuery playerQuery;
    private bool queryCreated;

    private void Awake()
    {
        view ??= GetComponent<PlayerStatusView>();
        viewModel = new PlayerStatusViewModel();
        view?.Bind(viewModel);
    }

    private void Update()
    {
        if (!TryInitializeQuery())
        {
            return;
        }

        // 只查找运行时真正生成的本地玩家。
        // PlayerTag 是预制体上的玩法标记，加载/切场景期间可能短暂出现在多个实体上；
        // LocalPlayerTag 才是 PlayerSpawnSystem 给当前客户端实例加上的唯一身份标记。
        if (!playerQuery.TryGetSingletonEntity<LocalPlayerTag>(out var playerEntity))
        {
            return;
        }

        var entityManager = world.EntityManager;

        // 玩家实体尚未完成全部烘焙或场景正在切换时，等待下一帧继续读取。
        if (!entityManager.HasComponent<CharacterCurrentHp>(playerEntity) ||
            !entityManager.HasComponent<CharacterMaxHp>(playerEntity) ||
            !entityManager.HasComponent<PlayerExperience>(playerEntity) ||
            !entityManager.HasComponent<PlayerLevelState>(playerEntity) ||
            !entityManager.HasComponent<PlayerGold>(playerEntity))
        {
            return;
        }

        var currentHealth = entityManager.GetComponentData<CharacterCurrentHp>(playerEntity);
        var maxHealth = entityManager.GetComponentData<CharacterMaxHp>(playerEntity);
        var experience = entityManager.GetComponentData<PlayerExperience>(playerEntity);
        var levelState = entityManager.GetComponentData<PlayerLevelState>(playerEntity);
        var gold = entityManager.GetComponentData<PlayerGold>(playerEntity);

        viewModel.SetState(
            currentHealth.Value,
            maxHealth.Value,
            experience.Value,
            levelState.NextLevelExperience,
            levelState.Level,
            gold.Value);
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
            playerQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<LocalPlayerTag>());
            queryCreated = true;
        }

        return true;
    }

    private void OnDestroy()
    {
        view?.Unbind();
        viewModel?.Dispose();

        // Play Mode 停止时，Entities World 可能先于 MonoBehaviour 销毁。
        // World 已经释放后不能再次 Dispose 查询，否则会访问已清理的内部 HashMap。
        if (queryCreated && world != null && world.IsCreated)
        {
            playerQuery.Dispose();
        }

        // 无论查询由我们释放还是由 World 统一回收，都不再保留“已创建”状态。
        queryCreated = false;
    }
}
