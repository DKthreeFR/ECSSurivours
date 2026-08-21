using Unity.Entities;
using UnityEngine;
using System;
using Cysharp.Threading.Tasks;

// 将玩家 ECS 死亡状态同步到场景中的 DeathPanel。
// Bridge 挂在常驻的 UIManager 上，而不是挂在 DeathPanel 上，
// 这样面板隐藏时仍然可以继续检测玩家何时复活。
public sealed class PlayerDeathPanelBridge : MonoBehaviour
{
    private GameObject deathPanel;
    private World world;
    private EntityQuery playerQuery;
    private bool queryCreated;
    private Func<UniTask<GameObject>> panelLoader;
    private bool isLoadingPanel;

    public void Configure(GameObject panel)
    {
        deathPanel = panel;
        if (deathPanel != null)
        {
            deathPanel.SetActive(false);
        }
    }

    // UIManager 注入懒加载入口。死亡检测仍由 Bridge 负责，资源加载不放到 ECS 系统里。
    public void ConfigureLoader(Func<UniTask<GameObject>> loader)
    {
        panelLoader = loader;
    }

    private void Update()
    {
        if (!TryGetPlayer(out var player))
        {
            if (deathPanel != null)
            {
                deathPanel.SetActive(false);
            }
            return;
        }

        var entityManager = world.EntityManager;
        // 复活次数耗尽时由 RestartPanel 表达本局失败，不能再显示普通死亡等待面板。
        var isGameOver = entityManager.HasComponent<PlayerGameOver>(player) &&
                         entityManager.IsComponentEnabled<PlayerGameOver>(player);
        var shouldShow = !isGameOver &&
                         entityManager.HasComponent<CharacterDead>(player) &&
                         entityManager.IsComponentEnabled<CharacterDead>(player);

        if (shouldShow && deathPanel == null && panelLoader != null && !isLoadingPanel)
        {
            LoadPanelAsync().Forget();
            return;
        }

        if (deathPanel == null)
        {
            return;
        }

        if (deathPanel.activeSelf != shouldShow)
        {
            deathPanel.SetActive(shouldShow);
        }
    }

    private async UniTaskVoid LoadPanelAsync()
    {
        isLoadingPanel = true;
        try
        {
            Configure(await panelLoader());
        }
        finally
        {
            isLoadingPanel = false;
        }
    }

    private bool TryGetPlayer(out Entity player)
    {
        player = Entity.Null;
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                return false;
            }

            playerQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<PlayerTag>());
            queryCreated = true;
        }

        return playerQuery.TryGetSingletonEntity<PlayerTag>(out player);
    }

    private void OnDestroy()
    {
        if (queryCreated && world != null && world.IsCreated)
        {
            playerQuery.Dispose();
        }

        queryCreated = false;
    }
}
