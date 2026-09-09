using UnityEngine;

/// <summary>
/// 本机 HybridCLR 与 YooAsset 发布流程的可持久化配置。
/// 选中此资源即可从 Inspector 打开热更新发布工具。
/// </summary>
[CreateAssetMenu(fileName = "HotUpdatePublishProfile", menuName = "热更新/发布配置")]
public sealed class HotUpdatePublishProfile : ScriptableObject
{
    [Header("目标平台")]
    [Tooltip("Unity 与 HybridCLR 使用的 BuildTarget 名称。")]
    public string buildTargetName = "StandaloneWindows64";
    [Tooltip("资源服务器目录名，可按项目服务端约定自行填写。")]
    public string serverPlatformFolder = "PC";

    [Header("发布模式")]
    public bool includeCodeHotUpdate = true;
    [Tooltip("仅用于 YooAsset 构建输出与资源包清单的版本号。")]
    public string packageVersion = "0.1.0";
    [Tooltip("勾选后使用 PlayerSettings 中当前项目的 Version；取消后使用下方手动项目版本号。")]
    public bool useCurrentProjectVersion = true;
    [Tooltip("仅在不读取当前项目版本号时使用；它决定资源服务器路径的最后一级目录。")]
    public string manualProjectVersion = "0.1.0";
    [Header("YooAsset 构建参数")]
    [HideInInspector]
    [Tooltip("ECompressOption 的枚举值。默认 LZ4。")]
    public int compressionOption = 2;
    [HideInInspector]
    [Tooltip("EBundledCopyOption 的枚举值。默认 ClearAndCopyAll。")]
    public int bundledCopyOption = 1;
    public bool keepLocalBuildOutput = true;

    [Header("要构建并发布的资源包")]
    public bool publishDefaultPackage;
    public bool publishScene;
    public bool publishCharacter;
    public bool publishUIPrefab;

    [Header("本机资源服务器")]
    public string serverRoot = "D:/MyHTTPServer";
    public string serverProjectName = "SurvivorsTutorial-Project";
}
