using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 客户端场景加载管理器。
/// 统一封装 YooAsset 场景包、资源系统初始化等待和重复加载保护。
/// </summary>
public sealed class MyScenenManager : MonoBehaviour
{
    /// <summary>
    /// 当前客户端唯一的场景管理器实例。
    /// </summary>
    public static MyScenenManager Instance { get; private set; }

    private const string ScenePackageName = "Scene";
    private const string GameSceneAddress = "GameScene";
    private const string CharacterSelectSceneAddress = "CharacterSelectScene";
    private const string MainSceneAddress = "MainScene";

    private bool isLoading;

    /// <summary>
    /// 注册唯一实例并让场景管理器跨场景存在。
    /// </summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// 获取场景管理器实例；如果当前场景没有预先放置，则运行时自动创建。
    /// </summary>
    /// <returns>客户端唯一的场景管理器。</returns>
    public static MyScenenManager GetOrCreate()
    {
        if (Instance != null)
        {
            return Instance;
        }

        Instance = FindFirstObjectByType<MyScenenManager>();

        if (Instance != null)
        {
            return Instance;
        }

        var managerObject = new GameObject(nameof(MyScenenManager));
        Instance = managerObject.AddComponent<MyScenenManager>();
        return Instance;
    }

    /// <summary>
    /// 加载正式游戏场景。
    /// 房间服务端确认进入游戏状态后，网络房间模块只需要调用这个业务入口。
    /// </summary>
    /// <returns>场景加载完成后的异步任务。</returns>
    public UniTask LoadGameSceneAsync()
    {
        return LoadSceneAsync(GameSceneAddress);
    }

    /// <summary>加载角色和武器选择场景。</summary>
    public UniTask LoadCharacterSelectSceneAsync()
    {
        return LoadSceneAsync(CharacterSelectSceneAddress);
    }

    /// <summary>返回主界面场景。</summary>
    public async UniTask LoadMainSceneAsync()
    {
        await LoadSceneAsync(MainSceneAddress);
        // 新一轮从主界面进入角色选择/游戏时允许玩家生成系统重新工作。
        PlayerSpawnSystem.EndRuntimeCleanup();
    }

    /// <summary>
    /// 按 YooAsset 地址加载场景包中的场景。
    /// 同一时间已有加载任务时忽略后续请求，避免重复加载同一个场景。
    /// </summary>
    /// <param name="sceneAddress">YooAsset Scene 包中的场景地址。</param>
    /// <returns>场景加载完成后的异步任务。</returns>
    public async UniTask LoadSceneAsync(string sceneAddress)
    {
        if (string.IsNullOrWhiteSpace(sceneAddress))
        {
            Debug.LogError("场景加载失败：场景地址为空。");
            return;
        }

        if (isLoading)
        {
            Debug.Log($"场景正在加载中，忽略重复请求: {sceneAddress}");
            return;
        }

        isLoading = true;

        try
        {
            await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);

            if (AssetLauncher.IsFailed)
            {
                Debug.LogError($"场景加载失败：资源系统启动失败，无法加载 {sceneAddress}。");
                return;
            }

            Debug.Log($"开始加载场景: {sceneAddress}");
            await YooAssetManager.LoadSceneAsync(ScenePackageName, sceneAddress);
            Debug.Log($"场景加载完成: {sceneAddress}");
        }
        catch (Exception exception)
        {
            Debug.LogError($"场景加载异常: Address={sceneAddress}, Exception={exception}");
        }
        finally
        {
            isLoading = false;
        }
    }
}
