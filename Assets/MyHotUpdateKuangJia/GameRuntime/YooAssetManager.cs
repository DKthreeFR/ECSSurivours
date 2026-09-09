using UnityEngine;
using Cysharp.Threading.Tasks;
using YooAsset;
using System.Collections.Generic;
using System;
using UnityEngine.SceneManagement;

//关于资源服务器怎么设置路径名字请看GetURL方法
//现在是打包后需要手动移动到资源服务器 打首包时可以开启copy到SA文件夹 后面就不用了 后面每次新打包要移动过去
public static class YooAssetManager
{
  /// <summary>
  /// 资源启动/更新流程的阶段。
  /// </summary>
  public enum UpdateStage
  {
    None,
    Initializing,
    CheckingVersion,
    PreparingDownload,
    Downloading,
    Completed,
    Failed
  }

  /// <summary>
  /// 对外提供的整体更新状态。所有字节数都是跨资源包汇总后的结果。
  /// </summary>
  public readonly struct UpdateProgress
  {
    public UpdateStage Stage { get; }
    public string CurrentPackageName { get; }
    public long DownloadedBytes { get; }
    public long TotalDownloadBytes { get; }
    public int CompletedDownloadCount { get; }
    public int TotalDownloadCount { get; }
    public float Progress { get; }
    public string ErrorMessage { get; }

    public UpdateProgress(
      UpdateStage stage,
      string currentPackageName,
      long downloadedBytes,
      long totalDownloadBytes,
      int completedDownloadCount,
      int totalDownloadCount,
      float progress,
      string errorMessage)
    {
      Stage = stage;
      CurrentPackageName = currentPackageName;
      DownloadedBytes = downloadedBytes;
      TotalDownloadBytes = totalDownloadBytes;
      CompletedDownloadCount = completedDownloadCount;
      TotalDownloadCount = totalDownloadCount;
      Progress = progress;
      ErrorMessage = errorMessage;
    }
  }

   public static string hostServerIP = "127.0.0.1";
  public static string appName = Application.productName;
  public static string appVersion = Application.version;
  public const string DefaultPackageName  = "DefaultPackage";
  public static ResourcePackage DefaultPackage {get; private set;}

  // 已完成初始化的资源包。UIManager 和其他运行时模块可以据此等待资源系统就绪。
  private static readonly HashSet<string> initializedPackages = new HashSet<string>();
  // 防止开始按钮、重开按钮或其他入口同时请求 Single 模式场景切换。
  private static bool sceneLoading;
  // 防止退出 PlayMode 时多个对象重复执行资源包销毁。
  private static bool shutdownInProgress;
  private static UniTaskCompletionSource shutdownCompletionSource;

  /// <summary>
  /// 当前整体更新状态。没有下载任务时 Progress 会是 1。
  /// </summary>
  public static UpdateProgress CurrentUpdateProgress { get; private set; }

  /// <summary>
  /// 整体状态变化事件。UI、日志或启动页可以订阅，不需要修改下载流程。
  /// </summary>
  public static event Action<UpdateProgress> UpdateProgressChanged;

  /// <summary>
  /// 释放 YooAsset 资源前触发。UI 可以在材质被释放前先停用自己的 TMP 控件。
  /// </summary>
  public static event Action BeforeShutdown;

  private static bool shutdownNotificationSent;

  // 每个包独立保存总量和当前量，避免把不同大小的包简单平均。
  private static readonly Dictionary<string, long> packageTotalBytes = new Dictionary<string, long>();
  private static readonly Dictionary<string, long> packageDownloadedBytes = new Dictionary<string, long>();
  private static readonly Dictionary<string, int> packageTotalCounts = new Dictionary<string, int>();
  private static readonly Dictionary<string, int> packageDownloadedCounts = new Dictionary<string, int>();

  public static bool IsPackageInitialized(string packageName)
  {
      return !string.IsNullOrWhiteSpace(packageName) && initializedPackages.Contains(packageName);
  }

  // Unity 编辑器关闭 Domain Reload 时，静态字段不会自动恢复初始值。
  // 进入新一轮 PlayMode 前清理旧包状态，避免旧句柄被误认为仍然有效。
  public static void ResetForNewRuntime()
  {
    // 关闭 Domain Reload 时，上一轮运行的 UI 可能仍在销毁过程中。
    // 先通知它们停用 TMP，再清掉旧的 YooAsset 驱动。
    NotifyBeforeShutdown();

    if (YooAssets.IsInitialized)
    {
      // 这是进入新一轮 PlayMode 前的同步兜底。
      // 正常退出时会先走 ShutdownAsync；如果 Unity 没有给异步清理留下足够帧数，
      // 这里仍要确保旧驱动不会阻止新一轮初始化。
      YooAssets.Destroy();
    }

    DefaultPackage = null;
    downloader = null;
    totalDownloadCount = 0;
    totalDownloadBytes = 0;
    initializedPackages.Clear();
    packageVersionDic.Clear();
    downloaderDic.Clear();
    sceneLoading = false;
    shutdownInProgress = false;
    shutdownCompletionSource = null;
    shutdownNotificationSent = false;
    BeforeShutdown = null;
    ResetUpdateProgress();
  }

  private static void NotifyBeforeShutdown()
  {
    if (shutdownNotificationSent)
    {
      return;
    }

    shutdownNotificationSent = true;
    try
    {
      BeforeShutdown?.Invoke();
    }
    catch (Exception exception)
    {
      // UI 清理失败不能阻止资源系统继续释放，保留异常供 Console 定位。
      Debug.LogException(exception);
    }
  }

  /// <summary>
  /// 在新一轮资源启动前清空上一轮的汇总数据。
  /// </summary>
  public static void ResetUpdateProgress()
  {
    packageTotalBytes.Clear();
    packageDownloadedBytes.Clear();
    packageTotalCounts.Clear();
    packageDownloadedCounts.Clear();
    totalDownloadCount = 0;
    totalDownloadBytes = 0;
    CurrentUpdateProgress = new UpdateProgress(
      UpdateStage.None, string.Empty, 0, 0, 0, 0, 0f, string.Empty);
  }

  /// <summary>
  /// 更新非下载阶段的状态，例如初始化、检查版本和准备下载。
  /// </summary>
  public static void SetUpdateStage(UpdateStage stage, string currentPackageName = "", string errorMessage = "")
  {
    PublishUpdateProgress(stage, currentPackageName, errorMessage);
  }

  /// <summary>
  /// 标记资源启动流程已完成。
  /// </summary>
  public static void CompleteUpdate()
  {
    PublishUpdateProgress(UpdateStage.Completed, string.Empty, string.Empty, forceComplete: true);
  }

  /// <summary>
  /// 标记资源启动流程失败，并保留错误信息供界面显示。
  /// </summary>
  public static void FailUpdate(string errorMessage)
  {
    PublishUpdateProgress(UpdateStage.Failed, CurrentUpdateProgress.CurrentPackageName, errorMessage);
  }

  private static void PublishUpdateProgress(
    UpdateStage stage,
    string currentPackageName,
    string errorMessage,
    bool forceComplete = false)
  {
    long downloadedBytes = 0;
    long aggregateTotalBytes = 0;
    int completedCount = 0;
    int aggregateTotalCount = 0;

    foreach (var pair in packageTotalBytes)
    {
      aggregateTotalBytes += pair.Value;
      if (packageDownloadedBytes.TryGetValue(pair.Key, out long downloaded))
      {
        downloadedBytes += Math.Min(downloaded, pair.Value);
      }
    }

    foreach (var pair in packageTotalCounts)
    {
      aggregateTotalCount += pair.Value;
      if (packageDownloadedCounts.TryGetValue(pair.Key, out int downloaded))
      {
        completedCount += Math.Min(downloaded, pair.Value);
      }
    }

    if (forceComplete)
    {
      downloadedBytes = aggregateTotalBytes;
      completedCount = aggregateTotalCount;
    }

    float progress = aggregateTotalBytes > 0
      ? Mathf.Clamp01((float)downloadedBytes / aggregateTotalBytes)
      : (stage == UpdateStage.Completed ? 1f : 0f);

    totalDownloadBytes = aggregateTotalBytes;
    totalDownloadCount = aggregateTotalCount;
    CurrentUpdateProgress = new UpdateProgress(
      stage,
      currentPackageName ?? string.Empty,
      downloadedBytes,
      aggregateTotalBytes,
      completedCount,
      aggregateTotalCount,
      progress,
      errorMessage ?? string.Empty);

    try
    {
      UpdateProgressChanged?.Invoke(CurrentUpdateProgress);
    }
    catch (Exception exception)
    {
      // 订阅者是表现层，不能因为 UI 回调异常中断资源下载。
      Debug.LogException(exception);
    }
  }

  private static void RegisterPackageDownloadInfo(string packageName, ResourceDownloaderOperation downloader)
  {
    packageTotalBytes[packageName] = downloader.TotalDownloadBytes;
    packageDownloadedBytes[packageName] = 0;
    packageTotalCounts[packageName] = downloader.TotalDownloadCount;
    packageDownloadedCounts[packageName] = 0;
    PublishUpdateProgress(UpdateStage.PreparingDownload, packageName, string.Empty);
  }

  private static void ReportPackageProgress(DownloadProgressChangedEventArgs args)
  {
    packageDownloadedBytes[args.PackageName] = args.CurrentDownloadBytes;
    packageDownloadedCounts[args.PackageName] = args.CurrentDownloadCount;
    PublishUpdateProgress(UpdateStage.Downloading, args.PackageName, string.Empty);
  }

  private static void CompletePackageDownload(string packageName, ResourceDownloaderOperation downloader)
  {
    packageDownloadedBytes[packageName] = downloader.TotalDownloadBytes;
    packageDownloadedCounts[packageName] = downloader.TotalDownloadCount;
    PublishUpdateProgress(UpdateStage.Downloading, packageName, string.Empty);
  }

  /// <summary>
  /// 在退出 PlayMode 前释放 YooAsset 包、异步操作和 Unity 未使用资源。
  /// </summary>
  /// <remarks>
  /// 资源包销毁本身是 YooAsset 的异步操作。等待它完成后再销毁 YooAsset 总驱动，
  /// 并额外等待一帧，可以给文件流、场景句柄和 Unity 原生资源足够的收尾时间，
  /// 降低下一次 PlayMode 或 ParrelSync 编辑器启动时的文件占用冲突。
  /// </remarks>
  public static async UniTask ShutdownAsync()
  {
    if (shutdownInProgress)
    {
      if (shutdownCompletionSource != null)
      {
        await shutdownCompletionSource.Task;
      }

      return;
    }

    shutdownInProgress = true;
    shutdownCompletionSource = new UniTaskCompletionSource();

    try
    {
      // 先让 UI 释放对 TMP 材质、字体资源的使用，再进入异步包销毁流程。
      NotifyBeforeShutdown();

      // AssetLauncher 的 OnDestroy 可能早于 UIManager 执行。
      // 先让本帧所有 UI 对象完成 OnDisable/OnDestroy，再释放 YooAsset 材质和字体资源，
      // 避免 TMP_SubMeshUI 在 OnDisable 中访问已经被销毁的 Material。
      await UniTask.NextFrame();

      if (YooAssets.IsInitialized)
      {
        ResourcePackage[] packages = new List<ResourcePackage>(YooAssets.GetPackages()).ToArray();
        foreach (var package in packages)
        {
          if (package == null)
          {
            continue;
          }

          try
          {
            // 只有初始化成功的包才有可释放的资源句柄。
            if (package.InitializeStatus == EOperationStatus.Succeeded)
            {
              var destroyOperation = package.DestroyPackageAsync();
              await destroyOperation;
            }

            // DestroyPackageAsync 完成后才能从 YooAsset 注册表移除包。
            if (YooAssets.IsInitialized && YooAssets.ContainsPackage(package.PackageName))
            {
              YooAssets.RemovePackage(package.PackageName);
            }
          }
          catch (Exception exception)
          {
            // 某个包释放失败时继续清理其他包，最后的 YooAssets.Destroy 仍会执行兜底释放。
            Debug.LogWarning($"YooAsset 资源包释放失败，将执行强制清理：{package.PackageName}, {exception.Message}");
          }
        }

        YooAssets.Destroy();
      }

      // YooAssets.Destroy 会释放文件系统和驱动。
      // 退出 PlayMode 时不要主动调用 Resources.UnloadUnusedAssets：
      // 它可能在 TMP 的最后一次 OnDisable 之前回收字体材质，造成 MissingReferenceException。
      // Unity 编辑器/应用退出时会自行回收未使用资源。
      await UniTask.NextFrame();
    }
    finally
    {
      shutdownInProgress = false;
      shutdownCompletionSource.TrySetResult();
      shutdownCompletionSource = null;
    }
  }

  //资源版本号
  public static string resourceVersion = "1.0.0";
  public static ResourceDownloaderOperation downloader;

  public static int totalDownloadCount = 0;
    public static long totalDownloadBytes = 0;  

    //以包名存储资源版本号
    public static Dictionary<string,string> packageVersionDic = new Dictionary<string,string>();

    //以包名存储downLoader 方便后续扩展多包下载
  public static Dictionary<string,ResourceDownloaderOperation> downloaderDic = new Dictionary<string, ResourceDownloaderOperation>();


//初始化默认包
  public static async UniTask<InitializePackageOperation> Initialize(EPlayMode playMode)
  {
    // 初始化资源系统
    Debug.Log("初始化资源系统");
    SetUpdateStage(UpdateStage.Initializing);
    YooAssets.Initialize();

    // 创建默认的资源包
    // 获取指定的资源包，如果没有找到不会报错
    if (!YooAssets.TryGetPackage(DefaultPackageName, out var package))
    {
      package = YooAssets.CreatePackage(DefaultPackageName);
    }
    DefaultPackage = package;
    //初始化包资源
    InitializePackageOperation initOperation = await IntializePackageAsync(DefaultPackageName,playMode);
    return initOperation;

  }
  #region 包资源初始化
  //初始化包资源 根据包名进行初始化
  public static async UniTask<InitializePackageOperation> IntializePackageAsync(string packageName,EPlayMode playMode)
  {
     if (!YooAssets.TryGetPackage(packageName, out var package))
    {
        package = YooAssets.CreatePackage(packageName);
    }

     InitializePackageOperation initOperation = null;

    if (playMode == EPlayMode.EditorSimulateMode)
    {
        var packageRoot = GetEditorSimulatePackageRoot(packageName);
        var fileSystemParams = FileSystemParameters.CreateDefaultEditorFileSystemParameters(packageRoot);

        var createParameters = new EditorSimulateModeOptions();
        createParameters.EditorFileSystemParameters = fileSystemParams;

        initOperation = package.InitializePackageAsync(createParameters);
    }
  else if (playMode == EPlayMode.OfflinePlayMode)
    {
        var fileSystemParams = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();

        var createParameters = new OfflinePlayModeOptions();
        createParameters.BuiltinFileSystemParameters = fileSystemParams;

        initOperation = package.InitializePackageAsync(createParameters);
    }
     else if (playMode == EPlayMode.HostPlayMode)
    {
      //当于告诉YooAsset本地资源在哪远端资源在哪 后面其他方法才是比对版本
      // 1. 首包内置资源去 StreamingAssets 找
      // 2. 热更下载资源放到沙盒缓存
      // 3. 如果需要远端文件，就用 RemoteServices 拼 URL
      // 4. 当前这个包按 HostPlayMode 运行
        string defaultHostServer = GetHostServerURL(packageName);
        string fallbackHostServer = GetHostServerURL(packageName);
        IRemoteService remoteServices = new RemoteServices(defaultHostServer, fallbackHostServer);

        var cacheFileSystemParams = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remoteServices);
        var builtinFileSystemParams = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters();

        var createParameters = new HostPlayModeOptions();
        createParameters.BuiltinFileSystemParameters = builtinFileSystemParams;
        createParameters.CacheFileSystemParameters = cacheFileSystemParams;

        initOperation = package.InitializePackageAsync(createParameters);
    }

    await initOperation;



    if (initOperation.Status == EOperationStatus.Succeeded)
    {
        Debug.Log($"资源包初始化成功：{packageName}");
        initializedPackages.Add(packageName);
    }
    else
        Debug.LogError($"资源包初始化失败：{packageName}, {initOperation.Error}");

    return initOperation;
    // //初始化资源运行模式完成后 获取资源版本
    // var versionOperation = package.RequestPackageVersionAsync();
    // await versionOperation;

    // if (versionOperation.Status == EOperationStatus.Succeeded)
    // {
    //     //请求成功 此处只是获取版本号
    //     string packageVersion = versionOperation.PackageVersion;
    //     Debug.Log($"Request package Version : {packageVersion}");
    //     //获取完成版本号开始更新
    //     var loadOperation = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(packageVersion, 60));
    //      await loadOperation;

    //      if (loadOperation.Status == EOperationStatus.Succeeded)
    //     {
    //         //更新成功
    //     }
    //     else
    //    {
    //       //更新失败
    //      Debug.LogError(loadOperation.Error);
    //     }
    // }
    // else
    // {
    //     //请求失败
    //     Debug.LogError(versionOperation.Error);
    // }


  }
  //批量初始化资源包
  public static async UniTask<bool> IntializePackagesAsync(string[] packageNames,EPlayMode playMode)
  {
    bool isSuccess = true;
    InitializePackageOperation initOperation = null;
    string failedPackageName = "";
    
    foreach (var packageName in packageNames)
    {
      initOperation = await IntializePackageAsync(packageName,playMode);
      if(initOperation.Status != EOperationStatus.Succeeded)
      {
        failedPackageName = packageName;
        Debug.LogError($"资源包初始化失败：{packageName}, {initOperation.Error}");
        isSuccess = false;
        break;
      
      }
    }
    //返回一个bool让外面知道是否初始化成功
    return isSuccess;
  }
public static string GetHostServerURL(string packageName)
  {
     

#if UNITY_EDITOR
        if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.Android)
            return $"{hostServerIP}/{appName}/Android/{packageName}/{appVersion}";
        else if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.iOS)
            return $"{hostServerIP}/{appName}/IPhone/{packageName}/{appVersion}";
        else if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.WebGL)
            return $"{hostServerIP}/{appName}/WebGL/{packageName}/{appVersion}";
        else
            return $"{hostServerIP}/{appName}/PC/{packageName}/{appVersion}";

#else
        if (Application.platform == RuntimePlatform.Android)
            return $"{hostServerIP}/{appName}/Android/{packageName}/{appVersion}";
        else if (Application.platform == RuntimePlatform.IPhonePlayer)
            return $"{hostServerIP}/{appName}/IPhone/{packageName}/{appVersion}";
        else if (Application.platform == RuntimePlatform.WebGLPlayer)
            return $"{hostServerIP}/{appName}/WebGL/{packageName}/{appVersion}";
        else
            return $"{hostServerIP}/{appName}/PC/{packageName}/{appVersion}";
#endif
  }

#endregion
#region 获取资源版本号
//获取资源版本号
public static async UniTask<RequestPackageVersionOperation> RequestPackageVersion(string packageName = DefaultPackageName)
{
    // var package = YooAssets.GetPackage("DefaultPackage");
    // var versionOperation = package.RequestPackageVersionAsync();
    Debug.Log("请求资源版本号");
    SetUpdateStage(UpdateStage.CheckingVersion, packageName);
    var versionOperation = YooAssets.GetPackage(packageName).RequestPackageVersionAsync();

    await versionOperation;

    if (versionOperation.Status == EOperationStatus.Succeeded)
    {
        //请求成功
        resourceVersion = versionOperation.PackageVersion;
        //将版本号存储到字典中
        packageVersionDic[packageName] = resourceVersion;
        
        Debug.Log("成功获取资源版本号:" + resourceVersion);
    }
    else
    {
        //请求失败
        Debug.LogError(versionOperation.Error);
        return versionOperation;
    }
    var manifestOperation = await UpdatePackageManifest(resourceVersion, packageName);

    return versionOperation;
}
//批量获取资源版本号并以字典形式存储
public static async UniTask<bool> RequestPackageVersionsAsync(string[] packageNames)
{
    bool isSuccess = true;
    RequestPackageVersionOperation versionOperation = null;
    foreach (var packageName in packageNames)
    {
      versionOperation = await RequestPackageVersion(packageName);
      if(versionOperation.Status != EOperationStatus.Succeeded)
      {
        Debug.Log($"资源包{packageName}版本号获取失败:{versionOperation.Error}");
        isSuccess = false;
        break;
      }
    }
    //返回一个bool让外面知道是否获取成功
    return isSuccess;
}
#endregion
#region 获取更新清单
//获取更新清单
private static async UniTask<LoadPackageManifestOperation> UpdatePackageManifest(string packageVersion,string packageName = DefaultPackageName)
{
    // var package = YooAssets.GetPackage("DefaultPackage");
    Debug.Log("获取更新清单");
    var manifestOperation = YooAssets.GetPackage(packageName).LoadPackageManifestAsync(new LoadPackageManifestOptions(packageVersion, 60));
    await manifestOperation;

    if (manifestOperation.Status == EOperationStatus.Succeeded)
    {
        //更新成功
        Debug.Log($"更新清单已取得");
    }
    else
    {
        //更新失败
        Debug.LogError(manifestOperation.Error);
    }
    return manifestOperation;
}
//批量获取更新清单 已在请求资源版本中最后调用 没请求一个资源版本都会更新资源清单
// public static async UniTask<bool> UpdatePackageManifestsAsync(string[] packageNames)
//   {
//     bool isSuccess = true;
//     LoadPackageManifestOperation manifestOperation = null;
//     foreach (var packageName in packageNames)
//     {
//       manifestOperation = await UpdatePackageManifest(packageVersionDic[packageName], packageName);
//       if(manifestOperation.Status != EOperationStatus.Succeeded)
//       {
//         Debug.Log($"资源包{packageName}更新清单获取失败:{manifestOperation.Error}");
//         isSuccess = false;
//         break;
//       }
//     }
//     //返回一个bool让外面知道是否获取成功
//     return isSuccess;
//   }
#endregion
#region 更新资源
//计算这个包要更新的大小 计算更新大小和资源更新是把文档里的部分拆开来写了的
public static long GetDownLoadInfo(string packageName = DefaultPackageName)
  {

    int downloadingMaxNum = 10;
    int failedTryAgain = 3;
    // var package = YooAssets.GetPackage("DefaultPackage");
    // var downloader = package.CreateResourceDownloader(new ResourceDownloaderOptions(downloadingMaxNum, failedTryAgain));
    var downloader = YooAssets.GetPackage(packageName).CreateResourceDownloader(new ResourceDownloaderOptions(downloadingMaxNum, failedTryAgain));
    //将对应包的dowloader加入字典
    downloaderDic[packageName] = downloader;
    RegisterPackageDownloadInfo(packageName, downloader);
    //没有需要下载的资源
    if (downloader.TotalDownloadCount == 0)
    {        
        return 0;
    }

    //需要下载的文件总数和总大小
    totalDownloadCount = downloader.TotalDownloadCount;
    totalDownloadBytes = downloader.TotalDownloadBytes;    
   
    return totalDownloadBytes;
  }
  //计算所有包要更新的资源总大小
  public static long GetDownLoadInfo(string[] packageNames)
  {
    long totalSize = 0;
    foreach (var packageName in packageNames)
    {
      totalSize += GetDownLoadInfo(packageName);
    }
    return totalSize;
  }
  
  //更新资源 让外部往里填回调方法 也是方便外部拿到下载进度 可以点进对应的返回给外面的信息 查看外面可以拿到哪些信息
  public async static UniTask<ResourceDownloaderOperation> DownLoadUpdate(
    Action<DownloadCompletedEventArgs> onDownloadCompletedFunction,
    Action<DownloadErrorEventArgs> onDownloadErrorFunction,
    Action<DownloadProgressChangedEventArgs> onDownloadProgressChangedFunction,
    Action<DownloadFileStartedEventArgs> onDownloadFileStartedFunction,
    string packageName = DefaultPackageName)
  {
    var downloader = downloaderDic[packageName];
    if(downloader.TotalDownloadBytes == 0)
    {
        Debug.Log($"没有需要下载的资源:{packageName}");
         CompletePackageDownload(packageName, downloader);
         return downloader;
    }
    //注册回调方法
    if (onDownloadCompletedFunction != null)
    {
      downloader.DownloadCompleted += onDownloadCompletedFunction; //当下载器结束（无论成功或失败）
    }
    if (onDownloadErrorFunction != null)
    {
      downloader.DownloadError += onDownloadErrorFunction; //当下载器发生错误
    }
    downloader.DownloadProgressChanged += ReportPackageProgress;
    if (onDownloadProgressChangedFunction != null)
    {
      downloader.DownloadProgressChanged += onDownloadProgressChangedFunction; //当下载进度发生变化
    }
    if (onDownloadFileStartedFunction != null)
    {
      downloader.DownloadFileStarted += onDownloadFileStartedFunction; //当开始下载某个文件
    }

    //开启下载
    downloader.StartDownload();
    await downloader;

    //检测下载结果
    if (downloader.Status == EOperationStatus.Succeeded)
    {
        CompletePackageDownload(packageName, downloader);
    }
    else
    {
        FailUpdate(downloader.Error);
    }
    return downloader;
  }
  //更新所有包
  public async static UniTask<bool> DownLoadUpdates(
    Action<DownloadCompletedEventArgs> onDownloadCompletedFunction,
    Action<DownloadErrorEventArgs> onDownloadErrorFunction,
    Action<DownloadProgressChangedEventArgs> onDownloadProgressChangedFunction,
    Action<DownloadFileStartedEventArgs> onDownloadFileStartedFunction,
    string[] packageNames)
  {
    SetUpdateStage(UpdateStage.Downloading);
    bool isSuccess = true;
    ResourceDownloaderOperation downloader = null;
    foreach (var packageName in packageNames)
    {
        if (!downloaderDic.TryGetValue(packageName, out downloader) || downloader == null)
    {
        Debug.LogError($"资源包还没有创建下载器:{packageName}");
        isSuccess = false;
        break;
    }
      if (downloader.TotalDownloadBytes == 0)
      {
        Debug.Log($"资源包没有需要下载的内容:{packageName}");
        CompletePackageDownload(packageName, downloader);
        continue;
      }

      downloader = await DownLoadUpdate(onDownloadCompletedFunction, onDownloadErrorFunction, onDownloadProgressChangedFunction, onDownloadFileStartedFunction, packageName);
      if(downloader.Status != EOperationStatus.Succeeded)
      {
        Debug.Log($"资源包{packageName}下载失败:{downloader.Error}");
        FailUpdate(downloader.Error);
        isSuccess = false;
        break;
      }
    }
    // 下载完成后由 AssetLauncher 在 DLL 加载和其他启动步骤完成时统一标记 Completed。
    return isSuccess;
  }
#endregion



  /// <summary>
  /// 远端资源地址查询服务类
  /// </summary>
  private class RemoteServices : IRemoteService
{
    private readonly string _defaultHostServer;
    private readonly string _fallbackHostServer;

    public RemoteServices(string defaultHostServer, string fallbackHostServer)
    {
        _defaultHostServer = defaultHostServer;
        _fallbackHostServer = fallbackHostServer;
    }


    IReadOnlyList<string> IRemoteService.GetRemoteUrls(string fileName)
    {
        return new[]
        {
            $"{_defaultHostServer}/{fileName}",
            $"{_fallbackHostServer}/{fileName}"
        };
    }
  }
  
  #region 工具方法
  //提供给外部使用
  //异步加载资源
  public async static UniTask<T> LoadAssetAsync<T>(string packageName, string assetName) where T : UnityEngine.Object
  {
    if (!IsPackageInitialized(packageName))
    {
      Debug.LogError($"资源包尚未初始化，无法加载资源：{packageName}/{assetName}");
      return null;
    }

    //从对应包加载资源
    if (!YooAssets.TryGetPackage(packageName, out var package))
    {
      Debug.LogError($"找不到资源包：{packageName}");
      return null;
    }

    AssetHandle assetHandle = package.LoadAssetAsync<T>(assetName);
    await assetHandle;
    if (assetHandle.Status != EOperationStatus.Succeeded)
    {
      Debug.LogError($"加载资源失败：{packageName}/{assetName}，错误：{assetHandle.Error}");
      return null;
    }

    var obj = assetHandle.AssetObject;
    return obj as T;
  }
  //异步加载场景
  public async static UniTask LoadSceneAsync(string packageName, string sceneName)
  {
    if (sceneLoading)
    {
      Debug.LogWarning($"场景正在加载中，忽略重复请求：{packageName}/{sceneName}");
      return;
    }

    sceneLoading = true;
    try
    {
    if (!IsPackageInitialized(packageName))
    {
      Debug.LogError($"资源包尚未初始化，无法加载场景：{packageName}/{sceneName}");
      return;
    }

    if (!YooAssets.TryGetPackage(packageName, out var package))
    {
      Debug.LogError($"找不到场景资源包：{packageName}");
      return;
    }

    var sceneMode = UnityEngine.SceneManagement.LoadSceneMode.Single;
    var physicsMode = LocalPhysicsMode.None;
    bool allowSceneActivation = true;
    SceneHandle sceneHandle = package.LoadSceneAsync(sceneName, sceneMode, physicsMode, allowSceneActivation);
    await sceneHandle;
    if (sceneHandle.Status != EOperationStatus.Succeeded)
    {
      Debug.LogError($"加载场景失败：{packageName}/{sceneName}，错误：{sceneHandle.Error}");
    }
    }
    finally
    {
      sceneLoading = false;
    }
  }

  /// <summary>
  /// 每次 PlayMode 初始化编辑器模拟包时都重新构建，保证当前清单包含最新资源地址。
  /// </summary>
  private static string GetEditorSimulatePackageRoot(string packageName)
  {
#if UNITY_EDITOR
    var buildResult = EditorSimulateBuildInvoker.Build(packageName, (int)EBundleType.VirtualAssetBundle);
    if (buildResult == null || string.IsNullOrWhiteSpace(buildResult.PackageRootDirectory))
    {
      throw new InvalidOperationException($"YooAsset 编辑器模拟构建没有返回有效路径：{packageName}");
    }

    Debug.Log($"完成 YooAsset 编辑器模拟构建：{packageName}, Root={buildResult.PackageRootDirectory}");
    return buildResult.PackageRootDirectory;
#else
    throw new PlatformNotSupportedException("EditorSimulateMode 只能在 Unity Editor 中运行。");
#endif
  }

  #endregion
}
