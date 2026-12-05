using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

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
    private const string CharacterSelectSceneAddress = "CharacterSelectScene";
    private const string GlobalCanvasAddress = "GlobalCanvas";

    [Header("初始化面板预制体 面板直接持有以便在YooAsset初始化时就加载")]public GameObject InitPanelPrefab;
    public Canvas InitCanvas;

    // 面板 ID 到 YooAsset 地址的映射。
    // 业务代码只使用 UiPanelId，不直接依赖资源文件名，后续替换预制体时只需修改这里。
    private static readonly Dictionary<UiPanelId, string> PanelAddresses =
        new Dictionary<UiPanelId, string>
        {
            // 主菜单与全局 Canvas 一样来自 UIPrefab，不能再引用 MainScene 内的对象。
            { UiPanelId.MainMenu, "MainPanel" },
            { UiPanelId.Login, "LoginPanel" },
            { UiPanelId.Register, "RegisterPanel" },
            { UiPanelId.Lobby, "LobbyPanel" },
            { UiPanelId.CreateRoom, "CreateRoomPanel" },
            { UiPanelId.Tip, "TipPanel" },
            { UiPanelId.Room, "RoomPanel" },
            { UiPanelId.CharacterSelect, "CharacterAndWeaponSelectPanel" },
            { UiPanelId.UpgradeSelection, "UpgradeAttrPanel" },
            { UiPanelId.Shop, "UpgradeShopPanel" },
            { UiPanelId.Pause, "PausePanel" },
            { UiPanelId.Setting, "SettingPanel" },
            { UiPanelId.GameOver, "DeathPanel" },
            { UiPanelId.Restart, "RestartPanel" },
            { UiPanelId.Friends, "FriendsPanel" },
            { UiPanelId.Chat, "ChatPanel" },
            { UiPanelId.Init, "InitPanel" },
        };

    // 商店和属性升级面板使用的子资源地址。商店面板和属性升级面板加载自己的卡牌就直接通过UIManager这个寻址字段
    // 这些资源同样通过 YooAsset 加载，不再由 UIManager 持有 Inspector 预制体引用。
    private const string UpgradeAttrCardAddress = "UpgradeAttrCardView";
    private const string UpgradeWeaponCardAddress = "UpgradeWeaponCardView";
    private const string UpgradeItemCardAddress = "UpgradeItemCardView";
    private const string SingleSlotAddress = "SingleSlot";

    [Header("持久化 UI 根节点（为空时自动创建 Overlay Canvas）")]
    [SerializeField] private Transform runtimeUiRoot;

    // GlobalCanvas 必须在 UIPrefab 包可用后才创建。初始化未完成时，所有面板请求
    // 都等待这个根节点，避免重新引入场景内的临时 Canvas 作为父节点。
    private bool persistentUiInitializationFinished;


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

    // GetPanelAsync 也会被初始化流程、网络回调等代码直接调用，不一定经过
    // ShowPanelAsync 的 loadingPanels。因此首次创建中的面板需要共享同一个结果。
    private readonly Dictionary<UiPanelId, UniTaskCompletionSource<GameObject>> panelCreationWaiters =
        new Dictionary<UiPanelId, UniTaskCompletionSource<GameObject>>();

    // 面板对应的 ECS-to-UI Bridge。
    // UIManager 只负责创建和配置 Bridge，具体 ECS 数据读取仍由 Bridge 自己完成。
    private UpgradeAttrPanelBridge upgradeAttrPanelBridge;
    private UpgradeShopPanelBridge upgradeShopPanelBridge;
    private PlayerDeathPanelBridge playerDeathPanelBridge;
    private RestartPanelBridge restartPanelBridge;
    private EventSystem persistentEventSystem;
    private Button gameSettingsButton;
    private FriendsUiRuntimeAdapter friendsUiRuntimeAdapter;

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
        YooAssetManager.BeforeShutdown += PrepareForYooAssetShutdown;
        friendsUiRuntimeAdapter = new FriendsUiRuntimeAdapter(this);
        FriendsRuntime.SetUi(friendsUiRuntimeAdapter);

        // 先准备 UI 运行环境，再允许其他系统请求懒加载面板。
        EnsureEventSystemIsPersistent();
        EnsureDeathPanelBridge();
        EnsureRestartPanelBridge();

        // GlobalCanvas 与 MainPanel 均已移入 UIPrefab：资源系统就绪后再实例化，
        // 使跨场景常驻 UI 持有 UIPrefab 中的字体和材质，而非 MainScene 的依赖资源。
        InitializePersistentUiAsync().Forget();

        // 初始化面板属于 UI 自己的职责，避免 AssetLauncher 反向依赖 UIManager 所在程序集。
        if (InitPanelPrefab != null )
        {
            ShowInitPanel();
        }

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
    public void ShowInitPanel()
  {
    InitPanelPrefab.SetActive(true);
  }
  public void HideInitPanel()
  {
    InitPanelPrefab.SetActive(false);
  }



    // 获取面板实例。
    // 与 ShowPanel 的区别是：该方法返回异步结果，适合 DeathPanel Bridge 这类
    // 需要拿到实际 GameObject 后再绑定的组件。
    public async UniTask<GameObject> GetPanelAsync(UiPanelId panelId)
    {
        // MainMenu 是 MainScene 中已经存在的对象；缓存优先也能避免动态面板重复实例化。
        if (panelCache.TryGetValue(panelId, out var cachedPanel) && cachedPanel != null)
        {
            cachedPanel.SetActive(true);
            BringPanelToFront(cachedPanel);
            return cachedPanel;
        }

        if (!await WaitForRuntimeUiRootAsync())
        {
            Debug.LogError($"持久化 UI 根节点初始化失败，无法显示面板：{panelId}");
            return null;
        }

        if (!PanelAddresses.TryGetValue(panelId, out var address))
        {
            Debug.LogWarning($"UI 面板 {panelId} 没有配置 YooAsset 地址。");
            return null;
        }

        // 资源加载会跨越多帧。此时另一个入口（例如场景加载回调）也可能请求
        // MainMenu；它必须等待当前创建结果，而不能再次加载和 Instantiate。
        if (panelCreationWaiters.TryGetValue(panelId, out var existingWaiter))
        {
            return await existingWaiter.Task;
        }

        var creationWaiter = new UniTaskCompletionSource<GameObject>();
        panelCreationWaiters.Add(panelId, creationWaiter);
        try
        {
            // 缓存中没有面板时，才从 YooAsset 加载面板预制体。
            var prefab = await LoadUiAssetAsync<GameObject>(address);
            if (prefab == null || runtimeUiRoot == null)
            {
                creationWaiter.TrySetResult(null);
                return null;
            }

            // 将面板统一挂到持久化 Overlay Canvas 下，面板不依赖具体游戏场景的 Canvas。
            var panel = Instantiate(prefab, runtimeUiRoot, false);
            panel.SetActive(true);
            BringPanelToFront(panel);
            panelCache[panelId] = panel;
            creationWaiter.TrySetResult(panel);
            return panel;
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            creationWaiter.TrySetResult(null);
            return null;
        }
        finally
        {
            panelCreationWaiters.Remove(panelId);
        }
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
                case UiPanelId.MainMenu:
                case UiPanelId.Lobby:
                case UiPanelId.Tip:
                case UiPanelId.Room:
                    break;
                case UiPanelId.Login:
                    if (panel.GetComponent<LoginPanel>() == null) panel.AddComponent<LoginPanel>();
                    break;
                case UiPanelId.Register:
                    if (panel.GetComponent<RegisterPanel>() == null) panel.AddComponent<RegisterPanel>();
                    break;
                case UiPanelId.CreateRoom:
                    // 创建弹窗是新预制体，运行时补齐控制脚本后仍由 UIManager 统一缓存。
                    if (panel.GetComponent<CreateRoomPanel>() == null)
                    {
                        panel.AddComponent<CreateRoomPanel>();
                    }
                    break;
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
                case UiPanelId.Setting:
                    // 设置面板保留自己的按钮逻辑；这里仅确保旧预制体也能被正常配置。
                    if (panel.GetComponent<SettingPanel>() == null)
                    {
                        panel.AddComponent<SettingPanel>();
                    }
                    break;
                case UiPanelId.Friends:
                //面板脚本是热更新内容，不能为UIManager所直接引用
                    break;
                case UiPanelId.Chat:
                    break;
                case UiPanelId.Init:
                    if (panel.GetComponent<InitPanel>() == null) panel.AddComponent<InitPanel>();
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

    /// <summary>
    /// 缓存面板再次显示时，也必须重新成为 Canvas 的最后一个同级节点。
    /// 否则先打开再关闭的 FriendsPanel 会留在后创建的 RoomPanel 下方，虽然已激活却完全被遮住。
    /// </summary>
    private static void BringPanelToFront(GameObject panel)
    {
        if (panel != null && panel.transform.parent != null)
        {
            panel.transform.SetAsLastSibling();
        }
    }
#region 确保UIManager正常初始化的Ensure方法
    /// <summary>
    /// 从 UIPrefab 创建唯一的跨场景 UI 根节点及主菜单。
    /// 不能使用 MainScene 中的 Canvas，否则场景卸载后 TMP 字体/材质引用会失效。
    /// </summary>
    private async UniTaskVoid InitializePersistentUiAsync()
    {
        try
        {
            await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);
            if (AssetLauncher.IsFailed)
            {
                Debug.LogError("资源系统启动失败，无法创建持久化 GlobalCanvas。");
                return;
            }

            var globalCanvasPrefab = await LoadUiAssetAsync<GameObject>(GlobalCanvasAddress);
            if (globalCanvasPrefab == null)
            {
                Debug.LogError($"UI 根节点加载失败：{UiPackageName}/{GlobalCanvasAddress}");
                return;
            }

            var globalCanvas = Instantiate(globalCanvasPrefab);
            // GlobalCanvas 是单例组件。如果另一个场景对象错误地挂载了同一个组件，
            // 新实例会在 Awake 中被安排销毁。Destroy 在帧末才真正完成，不能只用
            // globalCanvas == null 判断，必须确认它成功成为了唯一实例。
            var globalCanvasComponent = globalCanvas != null
                ? globalCanvas.GetComponent<GlobalCanvas>()
                : null;
            if (globalCanvas == null || globalCanvasComponent == null ||
                GlobalCanvas.Instance != globalCanvasComponent)
            {
                Debug.LogError("GlobalCanvas 实例化后被销毁。请确认启动场景及其它场景中没有额外的 GlobalCanvas 组件。");
                if (globalCanvas != null)
                {
                    Destroy(globalCanvas);
                }
                return;
            }

            runtimeUiRoot = globalCanvas.transform;

            // GlobalCanvas 组件也会执行 DontDestroyOnLoad；这里显式声明生命周期，
            // 即使以后预制体上的脚本被误删，UI 根节点也不会退回场景生命周期。
            DontDestroyOnLoad(globalCanvas);

            var damageNumbersPrefab = await LoadUiAssetAsync<GameObject>("DamageNumbers");
            if (damageNumbersPrefab != null)
                Instantiate(damageNumbersPrefab, runtimeUiRoot).transform.SetAsFirstSibling();
            else
                Debug.LogError("伤害飘字预制体加载失败：UIPrefab/DamageNumbers。");

            var mainPanel = await GetPanelAsync(UiPanelId.MainMenu);
            if (mainPanel == null)
            {
                Debug.LogError("MainPanel 加载失败，主菜单不会显示。");
                return;
            }

            if (SceneManager.GetActiveScene().name == "MainScene")
            {
                mainPanel.SetActive(true);
            }
            else
            {
                mainPanel.SetActive(false);
            }
        }
        finally
        {
            persistentUiInitializationFinished = true;
        }
    }

    /// <summary>
    /// 启动期间其他系统可能先请求面板；统一等待从 YooAsset 创建的 GlobalCanvas。
    /// </summary>
    private async UniTask<bool> WaitForRuntimeUiRootAsync()
    {
        if (runtimeUiRoot != null)
        {
            return true;
        }

        await UniTask.WaitUntil(() => runtimeUiRoot != null || persistentUiInitializationFinished);
        return runtimeUiRoot != null;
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
        // 场景卸载会使 SubScene 中的预制体 Entity 立刻失效。先阻止动态玩家/武器
        // 继续为旧世界排队 ECB，等待本帧和下一帧初始化阶段的 ECB 都播放完成后，
        // 才销毁运行时玩家并加载新场景。
        //
        // 直接在按钮回调中销毁玩家并 LoadScene，会让 StraightBulletWeaponSystem 已经
        // 记录的 Instantiate 命令在 SubScene 卸载后播放，从而在 Player 中触发 Burst 崩溃。
        PlayerSpawnSystem.BeginRuntimeCleanup();

        try
        {
            await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate);
            PlayerSpawnSystem.DestroyRuntimePlayers();

            await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);
            if (AssetLauncher.IsFailed)
            {
                Debug.LogError("资源系统启动失败，无法重新开始游戏。");
                return;
            }

            await YooAssetManager.LoadSceneAsync(ScenePackageName, GameSceneAddress);
        }
        finally
        {
            // 新 GameScene 的 SubScene 会在场景加载后异步就绪；解除标记后，
            // PlayerSpawnSystem 会自然等待预制体引用可用再生成下一局玩家。
            PlayerSpawnSystem.EndRuntimeCleanup();
        }
    }
#endregion
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 删除新场景中可能携带的重复 EventSystem，并清理不应跨场景保留的低频界面。
        RemoveSceneEventSystemDuplicates();
        BindGameSettingsButton(scene);
        HidePanel(UiPanelId.UpgradeSelection);
        HidePanel(UiPanelId.Shop);
        HidePanel(UiPanelId.Pause);
        HidePanel(UiPanelId.Restart);
        HidePanel(UiPanelId.Setting);
        HidePanel(UiPanelId.CreateRoom);
        HidePanel(UiPanelId.Tip);
        HidePanel(UiPanelId.Login);
        HidePanel(UiPanelId.Register);
        HidePanel(UiPanelId.Chat);
        HidePanel(UiPanelId.Friends);

        // GlobalCanvas 会跨场景保留，进入 GameScene 后必须显式隐藏大厅 UI。
        if (scene.name == GameSceneAddress)
        {
            HidePanel(UiPanelId.MainMenu);
            HidePanel(UiPanelId.Room);
            HidePanel(UiPanelId.Lobby);
            HidePanel(UiPanelId.CharacterSelect);
        }
        else if (scene.name == "MainScene")
        {
            ShowPanel(UiPanelId.MainMenu);
            HidePanel(UiPanelId.Lobby);
            HidePanel(UiPanelId.Room);
            HidePanel(UiPanelId.CharacterSelect);
        }
        else if (scene.name == CharacterSelectSceneAddress)
        {
            // 选择场景里可能保留了一个编辑预览对象；真正运行对象统一由 UIManager 创建。
            var preview = FindFirstObjectByType<CharacterAndWeaponSelectPanel>();
            if (preview != null && runtimeUiRoot != null && preview.transform.parent != runtimeUiRoot)
            {
                Destroy(preview.gameObject);
            }
            HidePanel(UiPanelId.MainMenu);
            HidePanel(UiPanelId.Lobby);
            HidePanel(UiPanelId.Room);
            ShowPanel(UiPanelId.CharacterSelect);
        }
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

    /// <summary>
    /// 绑定 GameScene 的设置按钮。场景通过 YooAsset 重复加载时也会重新执行。
    /// </summary>
    private void BindGameSettingsButton(Scene scene)
    {
        if (gameSettingsButton != null)
        {
            gameSettingsButton.onClick.RemoveListener(ShowSettingsPanel);
            gameSettingsButton = null;
        }

        if (scene.name != GameSceneAddress)
        {
            return;
        }

        var buttonObject = GameObject.Find("BtnSetting");
        gameSettingsButton = buttonObject?.GetComponent<Button>();
        if (gameSettingsButton == null)
        {
            Debug.LogWarning("GameScene 中没有找到 BtnSetting，无法打开设置面板。");
            return;
        }

        gameSettingsButton.onClick.AddListener(ShowSettingsPanel);
    }

    private void ShowSettingsPanel()
    {
        ShowPanel(UiPanelId.Setting);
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
        gameSettingsButton?.onClick.RemoveListener(ShowSettingsPanel);
        YooAssetManager.BeforeShutdown -= PrepareForYooAssetShutdown;
        if (Instance == this) Instance = null;
        FriendsRuntime.ClearUi(friendsUiRuntimeAdapter);
        friendsUiRuntimeAdapter = null;

        PrepareForYooAssetShutdown();
    }

    /// <summary>
    /// YooAsset 释放前统一停用并销毁 UI。
    /// 先 SetActive(false) 触发 TMP 的 OnDisable，再 Destroy，避免材质已释放后才触发回调。
    /// </summary>
    private void PrepareForYooAssetShutdown()
    {
        // HUD、GlobalCanvas 等 UI 不一定由 panelCache 创建；先统一停用所有运行时 TMP 子网格，
        // 让 TMP 在材质仍然有效时完成 OnDisable，避免 YooAsset 释放字体材质后再访问它。
        foreach (var subMesh in Resources.FindObjectsOfTypeAll<TMP_SubMeshUI>())
        {
            if (subMesh != null && subMesh.gameObject.scene.IsValid())
            {
                subMesh.gameObject.SetActive(false);
            }
        }

        var initPanel = InitPanelPrefab;
        InitPanelPrefab = null;
        if (initPanel != null && initPanel.scene.IsValid())
        {
            initPanel.SetActive(false);
            Destroy(initPanel);
        }

        foreach (var panel in panelCache.Values)
        {
            if (panel != null) panel.SetActive(false);
        }

        foreach (var panel in panelCache.Values)
        {
            if (panel != null) Destroy(panel);
        }

        panelCache.Clear();
        assetCache.Clear();
    }
}
