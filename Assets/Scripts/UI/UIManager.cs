using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 全局 UI 框架入口：统一负责面板懒加载、缓存、显示和隐藏。
// 面板业务状态仍由各自 Bridge/View 负责，UIManager 不直接查询 ECS。
public sealed class UIManager : MonoBehaviour
{
    // 全局单例：UIManager 放在 MainScene，并通过 DontDestroyOnLoad 跨场景保留。
    // ECS 系统和其他 UI Bridge 通过它请求面板，而不需要查找场景中的 UI 对象。
    public static UIManager Instance { get; private set; }

    // 所有低频 UI 预制体都位于 YooAsset 的 UIPrefab 包中。
    private const string UiPackageName = "UIPrefab";
    private const string ScenePackageName = "Scene";
    private const string GameSceneAddress = "GameScene";

    // 面板 ID 到 YooAsset 地址的映射。
    // 业务代码只使用 UiPanelId，不直接依赖资源文件名，后续替换预制体时只需修改这里。
    private static readonly Dictionary<UiPanelId, string> PanelAddresses =
        new Dictionary<UiPanelId, string>
        {
            { UiPanelId.UpgradeSelection, "UpgradeAttrPanel" },
            { UiPanelId.Shop, "UpgradeShopPanel" },
            { UiPanelId.Pause, "PausePanel" },
            { UiPanelId.GameOver, "DeathPanel" },
            { UiPanelId.Restart, "RestartPanel" },
        };

    // 商店和属性升级面板使用的子资源地址。商店面板和属性升级面板加载自己的卡牌就直接通过UIManager这个寻址字段
    // 这些资源同样通过 YooAsset 加载，不再由 UIManager 持有 Inspector 预制体引用。
    private const string UpgradeAttrCardAddress = "UpgradeAttrCardView";
    private const string UpgradeWeaponCardAddress = "UpgradeWeaponCardView";
    private const string UpgradeItemCardAddress = "UpgradeItemCardView";
    private const string SingleSlotAddress = "SingleSlot";

    [Header("持久化 UI 根节点（为空时自动创建 Overlay Canvas）")]
    [SerializeField] private Transform runtimeUiRoot;


    // 面板实例缓存：Key 是稳定的面板 ID，Value 是已经实例化到 runtimeUiRoot 下的对象。
    // 面板隐藏时只 SetActive(false)，这样重复打开时无需重新加载或实例化。
    private readonly Dictionary<UiPanelId, GameObject> panelCache =
        new Dictionary<UiPanelId, GameObject>();

    // 子资源缓存：保存从 YooAsset 加载出来的原始资源对象。
    // 例如三种卡牌预制体和 SingleSlot 只会加载一次，多个面板可以共享它们。
    private readonly Dictionary<string, UnityEngine.Object> assetCache =
        new Dictionary<string, UnityEngine.Object>();

    // 防止同一个面板在异步加载尚未完成时被重复请求，避免重复实例化。
    private readonly HashSet<UiPanelId> loadingPanels = new HashSet<UiPanelId>();

    // 面板对应的 ECS-to-UI Bridge。
    // UIManager 只负责创建和配置 Bridge，具体 ECS 数据读取仍由 Bridge 自己完成。
    private UpgradeAttrPanelBridge upgradeAttrPanelBridge;
    private UpgradeShopPanelBridge upgradeShopPanelBridge;
    private PlayerDeathPanelBridge playerDeathPanelBridge;
    private RestartPanelBridge restartPanelBridge;
    private EventSystem persistentEventSystem;

    private void Awake()
    {
        // MainScene 和其他场景都可能意外放置 UIManager，只保留第一个实例。
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // 先准备 UI 运行环境，再允许其他系统请求懒加载面板。
        EnsureEventSystemIsPersistent();
        EnsureRuntimeUiRoot();
        EnsureDeathPanelBridge();
        EnsureRestartPanelBridge();

        // 场景切换时隐藏低频面板，避免从 GameScene 返回 MainScene 后残留旧界面。
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 统一显示入口：调用方不需要关心面板是否已经加载。
    // 实际流程是：查找缓存 -> 缓存不存在时加载预制体 -> 实例化 -> 配置 Bridge -> 显示。
    public void ShowPanel(UiPanelId panelId)
    {
        ShowPanelAsync(panelId).Forget();
    }

    // 统一隐藏入口：只禁用面板实例，保留它和已加载资源，供下一次显示复用。
    public void HidePanel(UiPanelId panelId)
    {
        if (panelCache.TryGetValue(panelId, out var panel) && panel != null)
        {
            panel.SetActive(false);
        }
    }

    // 获取面板实例。
    // 与 ShowPanel 的区别是：该方法返回异步结果，适合 DeathPanel Bridge 这类
    // 需要拿到实际 GameObject 后再绑定的组件。
    public async UniTask<GameObject> GetPanelAsync(UiPanelId panelId)
    {
        if (!PanelAddresses.TryGetValue(panelId, out var address))
        {
            Debug.LogWarning($"UI 面板 {panelId} 没有配置 YooAsset 地址。");
            return null;
        }

        // 优先使用实例缓存，避免重复 Instantiate。
        if (panelCache.TryGetValue(panelId, out var cachedPanel) && cachedPanel != null)
        {
            cachedPanel.SetActive(true);
            return cachedPanel;
        }

        // 缓存中没有面板时，才从 YooAsset 加载面板预制体。
        var prefab = await LoadUiAssetAsync<GameObject>(address);
        if (prefab == null || runtimeUiRoot == null)
        {
            return null;
        }

        // 将面板统一挂到持久化 Overlay Canvas 下，面板不依赖具体游戏场景的 Canvas。
        var panel = Instantiate(prefab, runtimeUiRoot, false);
        panel.SetActive(true);
        panelCache[panelId] = panel;
        return panel;
    }

    // 统一 UI 子资源获取入口。
    // 面板 View 不直接调用 YooAsset，而是由 UIManager 负责加载并把资源传给 Bridge/View。
    public async UniTask<T> GetAssetAsync<T>(string address)
        where T : UnityEngine.Object
    {
        if (string.IsNullOrWhiteSpace(address)) return null;
        if (assetCache.TryGetValue(address, out var cached))
        {
            return cached as T;
        }

        // 只有第一次请求某个地址时才会访问 YooAsset。
        var asset = await LoadUiAssetAsync<T>(address);
        if (asset != null) assetCache[address] = asset;
        return asset;
    }

    private async UniTaskVoid ShowPanelAsync(UiPanelId panelId)
    {
        // 同一个面板正在加载时，忽略后续重复请求。
        if (!loadingPanels.Add(panelId)) return;

        try
        {
            var panel = await GetPanelAsync(panelId);
            if (panel == null) return;

            // 不同面板只在首次创建或再次显示前执行自己的 Bridge 配置。
            // 这里保留少量差异化逻辑，统一入口仍然由 ShowPanel 控制。
            switch (panelId)
            {
                case UiPanelId.UpgradeSelection:
                    await ConfigureUpgradeAttrPanelAsync(panel);
                    upgradeAttrPanelBridge.ShowFromEcs();
                    break;
                case UiPanelId.Shop:
                    await ConfigureShopPanelAsync(panel);
                    upgradeShopPanelBridge.ShowFromEcs();
                    break;
                case UiPanelId.GameOver:
                    playerDeathPanelBridge?.Configure(panel);
                    break;
                case UiPanelId.Restart:
                    restartPanelBridge?.Configure(panel);
                    break;
            }

            panel.SetActive(true);
        }
        finally
        {
          //显示完面板后移除hashSet里的panelId 让下次仍然能够执行函数里第一段的避免重复加载
            loadingPanels.Remove(panelId);
        }
    }

    private async UniTask ConfigureUpgradeAttrPanelAsync(GameObject panel)
    {
        // 属性升级面板和商店面板都可能包含 PlayerAttrView，运行时自动补齐其 View/Bridge。
        EnsurePlayerAttributeBridges(panel);
        upgradeAttrPanelBridge = panel.GetComponent<UpgradeAttrPanelBridge>() ??
                                 panel.AddComponent<UpgradeAttrPanelBridge>();
        // 属性卡预制体也从 YooAsset 获取，View 只负责实例化和显示。
        var cardPrefab = await GetAssetAsync<GameObject>(UpgradeAttrCardAddress);

        //将属性卡预制体传给升级属性的View界面
        upgradeAttrPanelBridge.Configure(cardPrefab);
    }

    private async UniTask ConfigureShopPanelAsync(GameObject panel)
    {
        EnsurePlayerAttributeBridges(panel);
        upgradeShopPanelBridge = panel.GetComponent<UpgradeShopPanelBridge>() ??
                                 panel.AddComponent<UpgradeShopPanelBridge>();

        // 商店需要三类子资源：武器卡、道具卡和玩家物品栏位。
        // GetAssetAsync 内部有缓存，因此同一资源不会被重复加载。
        var weaponPrefab = await GetAssetAsync<GameObject>(UpgradeWeaponCardAddress);
        var itemPrefab = await GetAssetAsync<GameObject>(UpgradeItemCardAddress);
        var slotPrefab = await GetAssetAsync<GameObject>(SingleSlotAddress);

        //通过这个将预制体传给View界面
        upgradeShopPanelBridge.Configure(weaponPrefab, itemPrefab, slotPrefab);
    }

    // 加载 UI 资源，确保资源系统已初始化。
    private async UniTask<T> LoadUiAssetAsync<T>(string address)
        where T : UnityEngine.Object
    {
        // YooAsset 初始化是异步的，面板请求可能早于资源系统完成初始化。
        // 这里等待启动成功或失败，避免在资源包未准备好时直接调用 LoadAssetAsync。
        await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);
        if (AssetLauncher.IsFailed)
        {
            Debug.LogError($"资源系统启动失败，无法加载 UI 资源：{UiPackageName}/{address}");
            return null;
        }

        var asset = await YooAssetManager.LoadAssetAsync<T>(UiPackageName, address);
        if (asset == null)
        {
            Debug.LogError($"UI 资源加载失败：{UiPackageName}/{address}");
        }

        return asset;
    }
#region 确保UIManager正常初始化的Ensure方法
    private void EnsureRuntimeUiRoot()
    {
        // 如果 MainScene 已手动配置根节点，则直接复用；否则动态创建全屏 Overlay Canvas。
        if (runtimeUiRoot != null)
        {
            runtimeUiRoot.gameObject.SetActive(true);
            return;
        }

        var canvasObject = new GameObject(
            "PersistentUIOverlay",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // 使用较高层级，保证低频弹窗显示在 GameScene 的 HUD 之上。
        canvas.sortingOrder = 100;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        runtimeUiRoot = canvasObject.transform;
    }

    private void EnsureEventSystemIsPersistent()
    {
        // UI 按钮需要 EventSystem。优先使用当前场景已有对象，并将其持久化。
        var eventSystem = EventSystem.current ?? FindObjectOfType<EventSystem>();
        persistentEventSystem = eventSystem;
        if (persistentEventSystem != null && persistentEventSystem.gameObject.scene.IsValid())
        {
            DontDestroyOnLoad(persistentEventSystem.gameObject);
        }
    }

    private void EnsureDeathPanelBridge()
    {
        // DeathPanel 需要在面板隐藏时仍持续监听玩家死亡状态，因此 Bridge 挂在 UIManager 上。
        playerDeathPanelBridge = GetComponent<PlayerDeathPanelBridge>() ??
                                 gameObject.AddComponent<PlayerDeathPanelBridge>();
        playerDeathPanelBridge.ConfigureLoader(async () => await GetPanelAsync(UiPanelId.GameOver));
    }

    private void EnsureRestartPanelBridge()
    {
        restartPanelBridge = GetComponent<RestartPanelBridge>() ??
                             gameObject.AddComponent<RestartPanelBridge>();
    }

    // RestartPanel 通过此统一入口重载一局新的 GameScene。
    // YooAsset 使用 Single 模式加载，旧 GameScene 和其中的 ECS 世界会随之销毁。
    public static async UniTask RestartGameAsync()
    {
        // 动态玩家不属于 GameScene SubScene，必须在加载下一局前主动销毁。
        // 否则旧玩家会保留失效的 CameraTarget，并阻止新一局生成本地玩家。
        PlayerSpawnSystem.DestroyRuntimePlayers();

        await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);
        if (AssetLauncher.IsFailed)
        {
            Debug.LogError("资源系统启动失败，无法重新开始游戏。");
            return;
        }

        await YooAssetManager.LoadSceneAsync(ScenePackageName, GameSceneAddress);
    }
#endregion
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 删除新场景中可能携带的重复 EventSystem，并清理不应跨场景保留的低频界面。
        RemoveSceneEventSystemDuplicates();
        HidePanel(UiPanelId.UpgradeSelection);
        HidePanel(UiPanelId.Shop);
        HidePanel(UiPanelId.Pause);
        HidePanel(UiPanelId.Restart);
    }

    private void RemoveSceneEventSystemDuplicates()
    {
        if (persistentEventSystem == null) return;
        var eventSystems = FindObjectsOfType<EventSystem>(true);
        foreach (var eventSystem in eventSystems)
        {
            if (eventSystem != persistentEventSystem) Destroy(eventSystem.gameObject);
        }
    }

    private static void EnsurePlayerAttributeBridges(GameObject panel)
    {
        // 面板预制体只需要保留 PlayerAttrView 节点，不强制要求手动挂 Bridge。
        // 这样属性升级面板和商店面板可以共用同一套属性同步逻辑。
        foreach (var transform in panel.GetComponentsInChildren<Transform>(true))
        {
            if (transform.name != "PlayerAttrView") continue;
            if (transform.GetComponent<PlayerAttributePanelView>() == null)
                transform.gameObject.AddComponent<PlayerAttributePanelView>();
            if (transform.GetComponent<PlayerAttributePanelBridge>() == null)
                transform.gameObject.AddComponent<PlayerAttributePanelBridge>();
        }
    }

    private void OnDestroy()
    {
        // 取消场景事件，销毁 UIManager 时释放它创建的面板实例。
        // YooAsset 的原始资源由资源系统管理，这里只清空本地引用缓存。
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
        foreach (var panel in panelCache.Values)
        {
            if (panel != null) Destroy(panel);
        }
        panelCache.Clear();
        assetCache.Clear();
    }
}
