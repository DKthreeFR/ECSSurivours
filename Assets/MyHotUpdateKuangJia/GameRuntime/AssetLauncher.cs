using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using YooAsset;
using System.Reflection;
using HybridCLR;
using System;

[Serializable]
class PackageUpdateConfig
{
    [SerializeField] private string[] packages;

    public string[] Packages => packages;
}
public class AssetLauncher : MonoBehaviour
{
  //YooAsset相关
  public EPlayMode playMode = EPlayMode.EditorSimulateMode;

  [Header("YooAssetManager服务器地址设定(带上协议 比如http://127.0.0.1)")]

  public string hostServerIP = "127.0.0.1";
  public string hostServerPort = "8082";

  // 资源系统启动完成后置为 true，供主界面和 UIManager 等模块等待。
  public static bool IsReady { get; private set; }
  // 启动流程失败后置为 true，避免 UI 无限等待一个永远不会就绪的资源系统。
  public static bool IsFailed { get; private set; }
  private static bool launchStarted;
  // 只有真正启动资源系统的 AssetLauncher 才拥有退出清理责任。
  // 这样场景中误放的重复启动器被销毁时，不会提前关闭全局 YooAsset。
  private bool ownsRuntime;

  //热更新代码相关
  private static Dictionary<string,TextAsset> s_assetDatas = new Dictionary<string,TextAsset>();
  private static List<string> AOTMetaAssemblyFiles{get;} = new List<string>(){"mscorlib.dll","System.dll","System.Core.dll","UnityEngine.CoreModule.dll"};
  private static Assembly _hotUpdateAssembly;
  public static Assembly HotUpdateAssembly{get{return _hotUpdateAssembly;}}

  // 关闭 Domain Reload 时，Unity 不会自动清空这些静态状态。
  // 在每次进入 PlayMode 前先清理 YooAsset 和启动器状态，避免重复初始化旧包。
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  private static void ResetRuntimeState()
  {
    IsReady = false;
    IsFailed = false;
    launchStarted = false;
    _hotUpdateAssembly = null;
    s_assetDatas.Clear();
    YooAssetManager.ResetForNewRuntime();
  }

  private void Start()
  {
    if (launchStarted)
    {
      Debug.LogWarning("检测到重复 AssetLauncher，忽略本次启动。");
      return;
    }

    launchStarted = true;
    ownsRuntime = true;
    IsReady = false;
    IsFailed = false;
    YooAssetManager.hostServerIP = hostServerIP + ":" + hostServerPort;
    YooAssetManager.appName = Application.productName;
    YooAssetManager.appVersion = Application.version;

    Launcher(playMode).Forget();
    DontDestroyOnLoad(gameObject);
  }

  /// <summary>
  /// PlayMode 结束或启动器被销毁时，等待 YooAsset 完成异步资源释放。
  /// </summary>
  private void OnDestroy()
  {
    if (!ownsRuntime)
    {
      return;
    }

    YooAssetManager.ShutdownAsync().Forget();
  }
  public async UniTaskVoid Launcher(EPlayMode playMode)
  {
    // 每次启动都从一份新的汇总状态开始，避免重复进入 PlayMode 沿用旧进度。
    YooAssetManager.ResetUpdateProgress();

    #region 默认包初始化以及下载
    //初始化资源系统 和 初始化默认包
    var initOperation = await YooAssetManager.Initialize(playMode);
    if(initOperation.Status == EOperationStatus.Succeeded)
    {
      Debug.Log("包初始化成功");
    }
    else
    {
      Debug.LogError($"包初始化失败:{initOperation.Error}");
          YooAssetManager.FailUpdate(initOperation.Error);
          IsFailed = true;
          return;
    }
    //请求资源版本号 获取后内部自动请求要更新的资源清单
    var versionOperation = await YooAssetManager.RequestPackageVersion();
    if(versionOperation.Status == EOperationStatus.Succeeded)
    { 
      Debug.Log($"资源版本号:{versionOperation.PackageVersion}");
    }
    else
    {
      Debug.LogError($"请求资源版本号失败:{versionOperation.Error}");
      YooAssetManager.FailUpdate(versionOperation.Error);
      IsFailed = true;
      return;
    }


    //获取要更新的内容大小
    var updateSize = YooAssetManager.GetDownLoadInfo();
    if(updateSize > 0)
    {
      Debug.Log($"要更新的内容大小:{updateSize}");
      //更新资源 后期应该改成由玩家决定是否下载资源
      var updateOperation = await YooAssetManager.DownLoadUpdate(
        (args) =>{Debug.Log($"下载完成:{args.Succeeded}");},
        (args) =>{Debug.Log($"下载错误:{args.ErrorInfo}");},
        (args) =>{Debug.Log($"下载进度:{args.Progress}");},
        (args) =>{Debug.Log($"开始下载文件:{args.FileName}");}
      );
      if(updateOperation.Status == EOperationStatus.Succeeded)
      {
        Debug.Log($"更新资源成功");
      }
      else
      {
        Debug.LogError($"更新资源失败:{updateOperation.Error}");
        YooAssetManager.FailUpdate(updateOperation.Error);
        IsFailed = true;
        return;
      }
    }
    else
    {
      Debug.Log($"没有要更新的内容");
    }
    // 就写在这里：此时 DefaultPackage 已确定可用
    string[] packageNames = await LoadUpdatePackageNames();

    if (packageNames == null)
    {
     Debug.LogError("读取热更新包配置失败，停止启动流程");
      YooAssetManager.FailUpdate("PackageUpdateConfig 读取失败");
      IsFailed = true;
      return;
    }

    #endregion

    //批量初始化其他包
   bool isSuccess = await YooAssetManager.IntializePackagesAsync(packageNames,playMode);
   if(isSuccess)
   {
    Debug.Log($"批量初始化其他包成功");
   }
   else
   {
    Debug.LogError($"批量初始化其他包失败");
    YooAssetManager.FailUpdate("批量初始化资源包失败");
    IsFailed = true;
    return;
   }
   //批量请求资源版本号
   isSuccess = await YooAssetManager.RequestPackageVersionsAsync(packageNames);
   if(isSuccess)
   {
    Debug.Log($"批量请求资源版本号成功");
   }
   else
   {
    Debug.LogError($"批量请求资源版本号失败");
    YooAssetManager.FailUpdate("批量请求资源版本号失败");
    IsFailed = true;
    return;
   }
   //获取要下载的资源总大小
   var downloadSize = YooAssetManager.GetDownLoadInfo(packageNames);
   if(downloadSize > 0)
   {
    Debug.Log($"要下载的资源总大小:{downloadSize}");
    //TODO 由玩家决定是否进行下载 后续可以改造成
    isSuccess = await YooAssetManager.DownLoadUpdates(
      (args) =>{Debug.Log($"下载完成:{args.Succeeded}");},
      (args) =>{Debug.Log($"下载错误:{args.ErrorInfo}");},
      (args) =>{Debug.Log($"下载进度:{args.Progress}");},
      (args) =>{Debug.Log($"开始下载文件:{args.FileName}");},
      packageNames
    );
    if(isSuccess)
    {
      Debug.Log($"批量下载资源成功");
        if (!await LoadOptionalHotUpdateCode(packageNames))
        {
          YooAssetManager.FailUpdate("热更新程序集加载失败");
          IsFailed = true;
          return;
        }
    }
   else
   {
    Debug.LogError($"批量下载资源失败");
    YooAssetManager.FailUpdate("批量下载资源失败");
    IsFailed = true;
    return;
   }
   }
   else
   {
    Debug.Log($"没有要下载的资源");
    if (!await LoadOptionalHotUpdateCode(packageNames))
    {
      YooAssetManager.FailUpdate("热更新程序集加载失败");
      IsFailed = true;
      return;
    }

    #region 如果在主场景就想使用热更新后的代码请更新完成后用反射的方式
    //通过反射拿到HotUpdateHelloWorld类
    // GameObject testCreateGameObject = new GameObject("TestCreateGameObject");
    // Type hotUpdateHelloWorldType = _hotUpdateAssembly.GetType("HotUpdateHelloWorld");
    // testCreateGameObject.AddComponent(hotUpdateHelloWorldType);
    #endregion

   }

   IsReady = true;
   YooAssetManager.CompleteUpdate();
   Debug.Log("YooAsset 资源系统启动完成");

  }

  // 只有配置中包含 Code 包时才加载 HybridCLR 文件。
  private async UniTask<bool> LoadOptionalHotUpdateCode(string[] packageNames)
  {
    if (!System.Array.Exists(packageNames, packageName => packageName == "Code"))
    {
      Debug.Log("PackageUpdateConfig 未配置 Code，跳过 HybridCLR DLL 加载");
      return true;
    }

    if (!await LoadDllFiles("Code"))
    {
      return false;
    }

    LoadMetaForAssemblies();
    return LoadHotUpdateAssembly("HotUpdate.dll");
  }

  // 从指定的 Code 包读取 HybridCLR DLL 和 AOT 元数据。
  private async UniTask<bool> LoadDllFiles(string packageName)
  {
    bool isSuccess = true;
    List<string> assets = new List<string>{"HotUpdate.dll"};
    assets.AddRange(AOTMetaAssemblyFiles);
    foreach(var asset in assets)
    {
      TextAsset  assetObj = await YooAssetManager.LoadAssetAsync<TextAsset>(packageName,asset);
      if(assetObj != null && assetObj.bytes != null && assetObj.bytes.Length > 0)
      {
        s_assetDatas[asset] = assetObj;
        Debug.Log($"加载资源:{asset}成功");
      }
      else
      {
        Debug.LogError($"加载资源:{packageName}/{asset}失败");
        isSuccess = false;
      }
    }

    return isSuccess;
  }
  //把文本文件变为byte[]
  public static byte[] ReadyBytes(string assetName)
  {
    if(s_assetDatas.TryGetValue(assetName,out TextAsset assetObj))
    {
      if(assetObj.bytes != null)
      {
        return assetObj.bytes;
      }
    }
    return Array.Empty<byte>();
  }
  //为AOT程序集补充和加载元数据
  private void LoadMetaForAssemblies()
  {
    Debug.Log($"开始为AOT程序集加载元数据");
        foreach (var aotDllName in AOTMetaAssemblyFiles)
        {
            byte[] dllBytes = ReadyBytes(aotDllName);
            // 执行补充元数据时内部会自动将dllBytes复制一份，调用完成后请不要将dllBytes保存，造成无谓的内存浪费
            //如果此处HybridCLR显示红色波浪线 应该是这个代码所属的程序集内没有引用HyBridCLR.Runtime导致的
            var err = HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly(dllBytes, HomologousImageMode.SuperSet);
              Debug.Log($"LoadMetadataForAOTAssembly:{aotDllName}. ret:{err}");
        }
  }
  //加载热更新程序集
  private bool LoadHotUpdateAssembly(string hotUpdateDllName)
  {
    Debug.Log($"开始加载热更新程序集");
    byte[] dllBytes = ReadyBytes(hotUpdateDllName);
    if(dllBytes == null || dllBytes.Length == 0)
    {
      Debug.Log($"加载热更新程序集失败:{hotUpdateDllName}");
      return false;
    }
    try
    {
    _hotUpdateAssembly = Assembly.Load(dllBytes);
    Debug.Log($"加载热更新程序集成功:{hotUpdateDllName}");
    return true;
    }catch(Exception e)
    {
      Debug.Log($"加载热更新程序集失败:{hotUpdateDllName} 错误信息:{e.Message}");
      return false;
    }
  }
  //从DefaultPackage加载PackageUpdateConfig文件该文件中包含了要更新的包名（一般来说所有包名都该写在里面）
  private async UniTask<string[]> LoadUpdatePackageNames()
{
    TextAsset configAsset =
        await YooAssetManager.LoadAssetAsync<TextAsset>(
            YooAssetManager.DefaultPackageName,
            "PackageUpdateConfig");

    if (configAsset == null)
    {
        Debug.LogError("未能从 DefaultPackage 加载 PackageUpdateConfig");
        return null;
    }

    PackageUpdateConfig config;

    try
    {
        config = JsonUtility.FromJson<PackageUpdateConfig>(
            configAsset.text);
    }
    catch (Exception e)
    {
        Debug.LogError($"解析 PackageUpdateConfig 失败：{e.Message}");
        return null;
    }

    if (config == null ||
        config.Packages == null ||
        config.Packages.Length == 0)
    {
        Debug.LogError("PackageUpdateConfig 中没有 packages 配置");
        return null;
    }

    var packageNames = new List<string>();

    foreach (var packageName in config.Packages)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            Debug.LogError("PackageUpdateConfig 包含空包名");
            return null;
        }

        if (packageName == YooAssetManager.DefaultPackageName)
        {
            Debug.LogError(
                "PackageUpdateConfig 不应包含 DefaultPackage");
            return null;
        }

        if (packageNames.Contains(packageName))
        {
            Debug.LogError(
                $"PackageUpdateConfig 包名重复：{packageName}");
            return null;
        }

        packageNames.Add(packageName);
    }

    return packageNames.ToArray();
}
}
