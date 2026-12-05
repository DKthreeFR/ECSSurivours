using Unity.Entities;
using UnityEngine;

// 共享的玩家属性 ECS-to-UI Bridge，可挂在属性升级面板或商店面板的 PlayerAttrView 上。
public sealed class PlayerAttributePanelBridge : MonoBehaviour
{
    private PlayerAttributePanelView view;
    private PlayerAttributeViewModel viewModel;
    private readonly UiPlayerQuery<PlayerTag> playerLookup = new();
    private World world => playerLookup.World;

    private void Awake()
    {
        view = GetComponent<PlayerAttributePanelView>() ?? gameObject.AddComponent<PlayerAttributePanelView>();
        viewModel = new PlayerAttributeViewModel();
        view.Bind(viewModel);
    }

    private void Update()
    {
        if (!TryGetPlayer(out var player)) return;
        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<CharacterMoveSpeed>(player) ||
            !entityManager.HasComponent<PlayerExpPickInfo>(player) ||
            !entityManager.HasComponent<CharacterMaxHp>(player)) return;

        var moveSpeed = entityManager.GetComponentData<CharacterMoveSpeed>(player).Value;
        var pickup = entityManager.GetComponentData<PlayerExpPickInfo>(player);
        var maxHp = entityManager.GetComponentData<CharacterMaxHp>(player).Value;
        viewModel.SetState(moveSpeed, pickup.AttractionRadius, pickup.AttractionSpeed, maxHp);
    }

    private bool TryGetPlayer(out Entity player) => playerLookup.TryGet(out player);

    private void OnDestroy()
    {
        view?.Unbind();
        viewModel?.Dispose();
        playerLookup.Dispose();
    }
}
