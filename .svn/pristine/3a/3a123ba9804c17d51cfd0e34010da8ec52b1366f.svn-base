using Unity.Entities;
using UnityEngine;
using System;
using Cysharp.Threading.Tasks;
using TMPro;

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
    private TMP_Text deathText;
    private EntityQuery networkStateQuery;

    public void Configure(GameObject panel)
    {
        deathPanel = panel;
        if (deathPanel != null)
        {
            deathPanel.SetActive(false);
            deathText = deathPanel.GetComponentInChildren<TMP_Text>(true);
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

        if (shouldShow && deathText != null)
        {
            deathText.text = $"You Dead\n复活倒计时: {GetRespawnSeconds(player)}秒";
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
                ComponentType.ReadOnly<LocalPlayerTag>());
            networkStateQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<NetworkPlayerPositionState>());
            queryCreated = true;
        }

        return playerQuery.TryGetSingletonEntity<LocalPlayerTag>(out player);
    }

    /// <summary>
    /// 读取服务端快照中的复活 Tick；单机则读取原有 PlayerRespawnState。
    /// UI 只显示倒计时，不参与复活判定。
    /// </summary>
    private int GetRespawnSeconds(Entity player)
    {
        var entityManager = world.EntityManager;
        if (entityManager.HasComponent<NetworkRoomPlayer>(player) &&
            networkStateQuery.TryGetSingletonEntity<NetworkPlayerPositionState>(out var stateEntity) &&
            entityManager.HasBuffer<NetworkPlayerPosition>(stateEntity))
        {
            var identity = entityManager.GetComponentData<NetworkRoomPlayer>(player);
            var positions = entityManager.GetBuffer<NetworkPlayerPosition>(stateEntity);
            foreach (var position in positions)
            {
                if (position.RoomPlayerId == identity.RoomPlayerId)
                {
                    return Mathf.Max(1, Mathf.CeilToInt(
                        position.RespawnTicksRemaining / (float)NetworkRespawnConstants.TickRate));
                }
            }
        }

        if (entityManager.HasComponent<PlayerRespawnState>(player))
        {
            var respawn = entityManager.GetComponentData<PlayerRespawnState>(player);
            return Mathf.Max(1, Mathf.CeilToInt(respawn.Delay - respawn.Timer));
        }

        return 1;
    }

    private void OnDestroy()
    {
        if (queryCreated && world != null && world.IsCreated)
        {
            playerQuery.Dispose();
            networkStateQuery.Dispose();
        }

        queryCreated = false;
    }
}
