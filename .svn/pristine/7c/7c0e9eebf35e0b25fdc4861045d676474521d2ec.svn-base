using Cysharp.Threading.Tasks;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

// 监听本局胜利或失败状态，并控制 RestartPanel 的显示和重新开始按钮。
// Bridge 常驻在 UIManager 上，因此 RestartPanel 本身隐藏时仍可继续检测 ECS 状态。
public sealed class RestartPanelBridge : MonoBehaviour
{
    private GameObject restartPanel;
    private Button restartButton;
    private World world;
    private EntityQuery playerQuery;
    private EntityQuery waveQuery;
    private bool queriesCreated;
    private bool isEndPanelRequested;
    private bool isRestarting;

    // UIManager 在首次加载 RestartPanel 后调用，Bridge 不持有 Inspector 面板引用。
    public void Configure(GameObject panel)
    {
        restartPanel = panel;
        restartButton = FindRestartButton(panel);
        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(RestartGame);
            restartButton.onClick.AddListener(RestartGame);
        }

        if (restartPanel != null)
        {
            restartPanel.SetActive(true);
        }
    }

    private void Update()
    {
        if (!TryGetEndState(out var isVictory, out var isDefeat))
        {
            return;
        }

        if (!isVictory && !isDefeat)
        {
            // 新对局的 ECS 状态已生成时，允许下一局结束后再次显示本面板。
            isEndPanelRequested = false;
            return;
        }

        if (isEndPanelRequested || isRestarting)
        {
            return;
        }

        isEndPanelRequested = true;
        // 结束时统一关闭会阻挡 RestartPanel 的低频面板。
        UIManager.Instance?.HidePanel(UiPanelId.UpgradeSelection);
        UIManager.Instance?.HidePanel(UiPanelId.Shop);
        UIManager.Instance?.HidePanel(UiPanelId.GameOver);
        UIManager.Instance?.ShowPanel(UiPanelId.Restart);
    }

    private void RestartGame()
    {
        if (isRestarting)
        {
            return;
        }

        RestartGameAsync().Forget();
    }

    private async UniTaskVoid RestartGameAsync()
    {
        isRestarting = true;
        if (restartButton != null)
        {
            restartButton.interactable = false;
        }

        try
        {
            await UIManager.RestartGameAsync();
        }
        finally
        {
            // 场景加载失败时恢复按钮；成功时旧 UI 面板会在场景切换中隐藏。
            isRestarting = false;
            if (restartButton != null && restartButton.gameObject.scene.IsValid())
            {
                restartButton.interactable = true;
            }
        }
    }

    private bool TryGetEndState(out bool isVictory, out bool isDefeat)
    {
        isVictory = false;
        isDefeat = false;
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                return false;
            }

            playerQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>());
            waveQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyWaveState>());
            queriesCreated = true;
        }

        var entityManager = world.EntityManager;
        if (playerQuery.TryGetSingletonEntity<PlayerTag>(out var playerEntity) &&
            entityManager.HasComponent<PlayerGameOver>(playerEntity))
        {
            isDefeat = entityManager.IsComponentEnabled<PlayerGameOver>(playerEntity);
        }

        if (waveQuery.TryGetSingletonEntity<EnemyWaveState>(out var waveEntity))
        {
            var waveState = entityManager.GetComponentData<EnemyWaveState>(waveEntity);
            isVictory = waveState.IsFinished && waveState.IsVictory;
        }

        return true;
    }

    private static Button FindRestartButton(GameObject panel)
    {
        if (panel == null)
        {
            return null;
        }

        foreach (var button in panel.GetComponentsInChildren<Button>(true))
        {
            if (button.name == "BtnRestart")
            {
                return button;
            }
        }

        Debug.LogError("RestartPanel 缺少名为 BtnRestart 的 Button。", panel);
        return null;
    }

    private void OnDestroy()
    {
        restartButton?.onClick.RemoveListener(RestartGame);
        if (queriesCreated && world != null && world.IsCreated)
        {
            playerQuery.Dispose();
            waveQuery.Dispose();
        }

        queriesCreated = false;
    }
}
