using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HybridCLR.Editor;
using HybridCLR.Editor.Commands;
using UnityEditor;
using UnityEngine;
using YooAsset;
using YooAsset.Editor;

/// <summary>
/// 提供 HybridCLR 编译、Code 包更新、YooAsset 构建及本机 HTTP 服务器发布的独立操作。
/// 支持项目已安装模块的常用目标平台；平台相关目录由 HybridCLR 设置自动解析。
/// </summary>
public sealed class HotUpdatePublishWindow : EditorWindow
{
    private const string BuildPipelineName = "ScriptableBuildPipeline";
    private const string DefaultServerRoot = "D:/MyHTTPServer";
    private const string HotUpdateBytesAssetPath = "Assets/MyHotUpdateKuangJia/HotUpdate/Code/HotUpdate.dll.bytes";

    private static readonly BuildTarget[] SupportedBuildTargets =
    {
        BuildTarget.StandaloneWindows64,
        BuildTarget.StandaloneWindows,
        BuildTarget.StandaloneOSX,
        BuildTarget.StandaloneLinux64,
        BuildTarget.Android,
        BuildTarget.iOS,
        BuildTarget.WebGL,
    };

    private string EffectiveProjectVersion => useCurrentProjectVersion
        ? PlayerSettings.bundleVersion
        : manualProjectVersion;

    private static readonly string[] PackageNames =
    {
        "DefaultPackage",
        "Scene",
        "Character",
        "UIPrefab",
        "Code",
    };

    private const string PreferencesPrefix = "SurvivorsTutorial.HotUpdatePublish.";

    private readonly Dictionary<string, bool> selectedPackages = new Dictionary<string, bool>();
    private readonly List<string> logs = new List<string>();

    private bool includeCodeHotUpdate;
    private bool useCurrentProjectVersion;
    private bool keepLocalBuildOutput;
    private ECompressOption compressionOption;
    private EBundledCopyOption bundledCopyOption;
    private string packageVersion;
    private string manualProjectVersion;
    private string serverRoot;
    private string serverProjectName;
    private string serverPlatformFolder;
    private BuildTarget targetPlatform;
    private HotUpdatePublishProfile profile;
    private Vector2 mainScrollPosition;
    private Vector2 logScrollPosition;
    private string lastOutputDirectory;

    [MenuItem("Tools/热更新/发布工具")]
    private static void Open()
    {
        GetWindow<HotUpdatePublishWindow>("热更新发布");
    }

    internal static void Open(HotUpdatePublishProfile profile)
    {
        var window = GetWindow<HotUpdatePublishWindow>("热更新发布");
        window.LoadProfile(profile);
        window.Show();
    }

    private void OnEnable()
    {
        minSize = new Vector2(520, 560);
        includeCodeHotUpdate = EditorPrefs.GetBool(PreferencesPrefix + "IncludeCode", true);
        useCurrentProjectVersion = EditorPrefs.GetBool(PreferencesPrefix + "UseCurrentProjectVersion", true);
        keepLocalBuildOutput = EditorPrefs.GetBool(PreferencesPrefix + "KeepBuildOutput", true);
        compressionOption = GetValidEnumValue(
            EditorPrefs.GetInt(PreferencesPrefix + "CompressionOption", (int)ECompressOption.LZ4),
            ECompressOption.LZ4);
        bundledCopyOption = GetValidEnumValue(
            EditorPrefs.GetInt(PreferencesPrefix + "BundledCopyOption", (int)EBundledCopyOption.ClearAndCopyAll),
            EBundledCopyOption.ClearAndCopyAll);
        packageVersion = EditorPrefs.GetString(PreferencesPrefix + "PackageVersion", "0.1.0");
        manualProjectVersion = EditorPrefs.GetString(PreferencesPrefix + "ManualProjectVersion", PlayerSettings.bundleVersion);
        serverRoot = EditorPrefs.GetString(PreferencesPrefix + "ServerRoot", DefaultServerRoot);
        serverProjectName = EditorPrefs.GetString(PreferencesPrefix + "ServerProject", PlayerSettings.productName);
        targetPlatform = ParseBuildTarget(EditorPrefs.GetString(PreferencesPrefix + "BuildTarget", BuildTarget.StandaloneWindows64.ToString()));
        serverPlatformFolder = EditorPrefs.GetString(PreferencesPrefix + "ServerPlatformFolder", GetDefaultServerPlatformFolder(targetPlatform));

        foreach (var packageName in PackageNames)
        {
            var defaultValue = packageName == "Code";
            selectedPackages[packageName] = EditorPrefs.GetBool(PreferencesPrefix + "Package." + packageName, defaultValue);
        }
    }

    private void OnDisable()
    {
        SavePreferences();
    }

    private void LoadProfile(HotUpdatePublishProfile sourceProfile)
    {
        profile = sourceProfile;
        if (profile == null)
        {
            return;
        }

        includeCodeHotUpdate = profile.includeCodeHotUpdate;
        useCurrentProjectVersion = profile.useCurrentProjectVersion;
        keepLocalBuildOutput = profile.keepLocalBuildOutput;
        compressionOption = GetValidEnumValue(profile.compressionOption, ECompressOption.LZ4);
        bundledCopyOption = GetValidEnumValue(profile.bundledCopyOption, EBundledCopyOption.ClearAndCopyAll);
        packageVersion = profile.packageVersion;
        manualProjectVersion = profile.manualProjectVersion;
        serverRoot = profile.serverRoot;
        serverProjectName = profile.serverProjectName;
        targetPlatform = ParseBuildTarget(profile.buildTargetName);
        serverPlatformFolder = string.IsNullOrWhiteSpace(profile.serverPlatformFolder)
            ? GetDefaultServerPlatformFolder(targetPlatform)
            : profile.serverPlatformFolder;
        selectedPackages["DefaultPackage"] = profile.publishDefaultPackage;
        selectedPackages["Scene"] = profile.publishScene;
        selectedPackages["Character"] = profile.publishCharacter;
        selectedPackages["UIPrefab"] = profile.publishUIPrefab;
        selectedPackages["Code"] = includeCodeHotUpdate;
        Repaint();
    }

    private void OnGUI()
    {
        DrawHeroHeader();
        EditorGUILayout.Space(4);
        mainScrollPosition = EditorGUILayout.BeginScrollView(mainScrollPosition);

        BeginSection("发布目标", "资源包版本决定 YooAsset 构建产物；项目版本决定资源服务器目标目录。");
        var currentTargetIndex = Math.Max(0, Array.IndexOf(SupportedBuildTargets, targetPlatform));
        var targetNames = SupportedBuildTargets.Select(target => target.ToString()).ToArray();
        var nextTarget = SupportedBuildTargets[EditorGUILayout.Popup("构建平台", currentTargetIndex, targetNames)];
        if (nextTarget != targetPlatform)
        {
            var oldDefaultFolder = GetDefaultServerPlatformFolder(targetPlatform);
            targetPlatform = nextTarget;
            if (string.IsNullOrWhiteSpace(serverPlatformFolder) || serverPlatformFolder == oldDefaultFolder)
            {
                serverPlatformFolder = GetDefaultServerPlatformFolder(targetPlatform);
            }
        }

        packageVersion = EditorGUILayout.TextField("资源包版本号", packageVersion);
        useCurrentProjectVersion = EditorGUILayout.ToggleLeft("读取当前项目版本号（PlayerSettings > Version）", useCurrentProjectVersion);
        using (new EditorGUI.DisabledScope(useCurrentProjectVersion))
        {
            manualProjectVersion = EditorGUILayout.TextField("手动项目版本号", manualProjectVersion);
        }
        EditorGUILayout.LabelField(
            "当前用于发布路径的项目版本",
            EffectiveProjectVersion + (useCurrentProjectVersion ? "  （读取当前项目）" : "  （手动输入）"));
        EditorGUILayout.HelpBox(
            "选择非当前平台时，Unity 必须已安装对应平台模块，HybridCLR 也必须已经为该平台完成配置。",
            MessageType.None);
        EndSection();

        BeginSection("YooAsset 构建参数", "以下设置仅由本发布工具使用，并会应用到本次选择的全部资源包。");
        compressionOption = (ECompressOption)EditorGUILayout.EnumPopup("Compression", compressionOption);
        bundledCopyOption = (EBundledCopyOption)EditorGUILayout.EnumPopup("Bundled Copy Option", bundledCopyOption);
        if (bundledCopyOption == EBundledCopyOption.ClearAndCopyByTags ||
            bundledCopyOption == EBundledCopyOption.OnlyCopyByTags)
        {
            EditorGUILayout.HelpBox("按标签拷贝时，标签参数仍使用各资源包在原 YooAsset Builder 中配置的值。", MessageType.Info);
        }
        EndSection();

        BeginSection("更新内容", "代码热更新会自动编译并将 HotUpdate.dll 转为 Code 包中的 bytes 资源。");
        includeCodeHotUpdate = EditorGUILayout.ToggleLeft("包含代码热更新（HybridCLR）", includeCodeHotUpdate);
        selectedPackages["Code"] = includeCodeHotUpdate;
        DrawPackageGrid();
        EndSection();

        BeginSection("资源服务器", "发布使用临时目录完成复制后再替换旧版本目录。", new Color(0.12f, 0.20f, 0.24f, 1f));
        serverRoot = EditorGUILayout.TextField("服务器根目录", serverRoot);
        serverProjectName = EditorGUILayout.TextField("项目目录名", serverProjectName);
        serverPlatformFolder = EditorGUILayout.TextField("平台目录名", serverPlatformFolder);
        EditorGUILayout.LabelField("发布路径", $"{serverRoot}/{serverProjectName}/{serverPlatformFolder}/{{包名}}/{EffectiveProjectVersion}");
        EditorGUILayout.HelpBox(
            $"构建来源：Bundles/{targetPlatform}/{{包名}}/{packageVersion}\n" +
            $"服务器目录：.../{{包名}}/{EffectiveProjectVersion}",
            MessageType.None);
        keepLocalBuildOutput = EditorGUILayout.ToggleLeft("发布成功后保留 Bundles 构建产物（推荐）", keepLocalBuildOutput);
        EndSection();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(EditorApplication.isCompiling))
        {
            var previousBackgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.20f, 0.52f, 0.90f, 1f);
            if (GUILayout.Button("1. 构建所选内容", GUILayout.Height(42)))
            {
                RequestBuild();
            }
            GUI.backgroundColor = new Color(0.21f, 0.72f, 0.43f, 1f);
            if (GUILayout.Button("2. 发布已构建产物", GUILayout.Height(42)))
            {
                RequestPublish();
            }
            GUI.backgroundColor = previousBackgroundColor;
        }
        EditorGUILayout.EndHorizontal();

        if (EditorApplication.isCompiling)
        {
            EditorGUILayout.HelpBox("Unity 正在编译脚本，请等待完成后再执行发布。", MessageType.Warning);
        }

        if (!string.IsNullOrEmpty(lastOutputDirectory) && Directory.Exists(lastOutputDirectory) &&
            GUILayout.Button("打开最近一次构建目录"))
        {
            EditorUtility.RevealInFinder(lastOutputDirectory);
        }

        DrawLogs();
        DrawUsageGuide();
        EditorGUILayout.EndScrollView();
    }

    private void DrawHeroHeader()
    {
        var headerRect = EditorGUILayout.GetControlRect(false, 66);
        EditorGUI.DrawRect(headerRect, new Color(0.08f, 0.13f, 0.20f, 1f));
        var titleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 19,
            normal = { textColor = new Color(0.82f, 0.93f, 1f, 1f) },
        };
        var subtitleStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            normal = { textColor = new Color(0.55f, 0.74f, 0.88f, 1f) },
        };
        GUI.Label(new Rect(headerRect.x + 16, headerRect.y + 10, headerRect.width - 32, 25), "热更新发布中心", titleStyle);
        var profileName = profile == null ? "临时配置" : profile.name;
        GUI.Label(new Rect(headerRect.x + 16, headerRect.y + 39, headerRect.width - 32, 20),
            $"HybridCLR  ·  YooAsset  ·  配置：{profileName}", subtitleStyle);
    }

    private static void BeginSection(string title, string description, Color? color = null)
    {
        var sectionColor = color ?? new Color(0.16f, 0.17f, 0.20f, 1f);
        var rect = EditorGUILayout.GetControlRect(false, 24);
        EditorGUI.DrawRect(rect, sectionColor);
        GUI.Label(new Rect(rect.x + 8, rect.y + 3, rect.width - 16, 18), title, EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(description, EditorStyles.miniLabel);
    }

    private static void EndSection()
    {
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(3);
    }

    private void DrawPackageGrid()
    {
        DrawPackageToggle("DefaultPackage", "配置与更新包列表");
        DrawPackageToggle("Scene", "场景资源");
        DrawPackageToggle("Character", "角色外观资源");
        DrawPackageToggle("UIPrefab", "UI 预制体与依赖");

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ToggleLeft(
            includeCodeHotUpdate ? "Code  ·  自动包含" : "Code  ·  仅资源热更新时不发布",
            includeCodeHotUpdate);
        EditorGUI.EndDisabledGroup();
    }

    private void DrawPackageToggle(string packageName, string description)
    {
        EditorGUILayout.BeginHorizontal();
        selectedPackages[packageName] = EditorGUILayout.Toggle(selectedPackages[packageName], GUILayout.Width(18));
        EditorGUILayout.LabelField(packageName, EditorStyles.boldLabel, GUILayout.Width(112));
        EditorGUILayout.LabelField(description, EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawLogs()
    {
        if (logs.Count == 0)
        {
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("执行记录", EditorStyles.boldLabel);
        logScrollPosition = EditorGUILayout.BeginScrollView(logScrollPosition, EditorStyles.helpBox, GUILayout.MinHeight(120));
        foreach (var line in logs)
        {
            EditorGUILayout.SelectableLabel(line, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(EditorGUIUtility.singleLineHeight));
        }
        EditorGUILayout.EndScrollView();
    }

    private static void DrawUsageGuide()
    {
        BeginSection("使用说明", "构建与发布已经拆分，可先检查 Bundles 产物，再决定是否上传。", new Color(0.15f, 0.20f, 0.16f, 1f));
        EditorGUILayout.HelpBox(
            "1. 选择构建平台、需要更新的资源包，并填写资源包版本号。\n" +
            "2. 若有代码改动，勾选“包含代码热更新”；仅资源更新时取消勾选。\n" +
            "3. 设置 Compression 与 Bundled Copy Option，然后点击“1. 构建所选内容”。\n" +
            "4. 确认 Bundles 目录中的产物正确后，选择读取或手动填写项目版本号，再点击“2. 发布已构建产物”。\n" +
            "5. 发布只复制现有构建产物，不会重新编译或构建；服务器缺失的层级目录会自动创建。",
            MessageType.Info);
        EndSection();
    }

    private void RequestBuild()
    {
        if (!TryGetBuildPlan(out var packages, out var validationError))
        {
            EditorUtility.DisplayDialog("无法开始构建", validationError, "知道了");
            return;
        }

        var packageText = string.Join("、", packages);
        var codeText = includeCodeHotUpdate
            ? "会先编译 HotUpdate.dll，并覆盖 Assets/MyHotUpdateKuangJia/HotUpdate/Code/HotUpdate.dll.bytes。\n"
            : "本次仅资源热更新，不会编译或覆盖 HotUpdate.dll.bytes。\n";
        var message =
            $"{codeText}" +
            $"将构建：{packageText}\n" +
            $"资源包版本：{packageVersion}\n" +
            $"Compression：{compressionOption}\n" +
            $"Bundled Copy Option：{bundledCopyOption}\n\n" +
            "构建结果会保留在 Bundles 目录，之后可单独点击发布。确认继续吗？";

        if (!EditorUtility.DisplayDialog("确认热更新构建", message, "开始构建", "取消"))
        {
            return;
        }

        EditorApplication.delayCall += () => Build(packages);
    }

    private void RequestPublish()
    {
        if (!TryGetPublishPlan(out var packages, out var validationError))
        {
            EditorUtility.DisplayDialog("无法开始发布", validationError, "知道了");
            return;
        }

        var message =
            $"将发布已构建产物：{string.Join("、", packages)}\n" +
            $"资源包版本：{packageVersion}\n" +
            $"服务器项目版本：{EffectiveProjectVersion}\n\n" +
            "此操作不会重新编译代码或构建 Bundle。目标服务器版本目录会在新文件复制完成后被替换。确认继续吗？";

        if (!EditorUtility.DisplayDialog("确认热更新发布", message, "开始发布", "取消"))
        {
            return;
        }

        EditorApplication.delayCall += () => Publish(packages);
    }

    private bool TryGetBuildPlan(out List<string> packages, out string error)
    {
        packages = PackageNames.Where(packageName => selectedPackages.TryGetValue(packageName, out var selected) && selected).ToList();
        if (includeCodeHotUpdate && !packages.Contains("Code"))
        {
            packages.Add("Code");
        }

        if (packages.Count == 0)
        {
            error = "请至少选择一个要构建的 YooAsset 包。";
            return false;
        }

        if (!IsSingleDirectoryName(packageVersion))
        {
            error = "资源包版本号不能为空，且不能包含路径分隔符或非法文件名字符。";
            return false;
        }

        error = null;
        return true;
    }

    private bool TryGetPublishPlan(out List<string> packages, out string error)
    {
        if (!TryGetBuildPlan(out packages, out error))
        {
            return false;
        }

        if (!IsSingleDirectoryName(EffectiveProjectVersion))
        {
            error = "项目版本号不能为空，且不能包含路径分隔符或非法文件名字符。";
            return false;
        }

        if (!IsSingleDirectoryName(serverProjectName))
        {
            error = "项目目录名不能为空，且不能包含路径分隔符或非法文件名字符。";
            return false;
        }

        if (!IsSingleDirectoryName(serverPlatformFolder))
        {
            error = "资源服务器的平台目录名不能为空，且不能包含路径分隔符或非法文件名字符。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(serverRoot) || !Path.IsPathRooted(serverRoot))
        {
            error = "服务器根目录必须是有效的绝对路径，例如 D:/MyHTTPServer。";
            return false;
        }

        foreach (var packageName in packages)
        {
            var sourceDirectory = GetBuildOutputDirectory(packageName);
            if (!Directory.Exists(sourceDirectory))
            {
                error = $"没有找到 {packageName} 的构建产物：{sourceDirectory}\n请先以当前平台和资源包版本执行“构建所选内容”。";
                return false;
            }
        }

        error = null;
        return true;
    }

    private void Build(IReadOnlyList<string> packages)
    {
        logs.Clear();
        try
        {
            Log("开始热更新构建。");
            if (includeCodeHotUpdate)
            {
                CompileAndCopyHotUpdateDll();
            }

            for (var index = 0; index < packages.Count; index++)
            {
                var packageName = packages[index];
                EditorUtility.DisplayProgressBar("热更新构建", $"构建 YooAsset 包：{packageName}", (float)index / packages.Count);
                lastOutputDirectory = BuildPackage(packageName);
            }

            SavePreferences();
            Log($"构建完成。资源包版本：{packageVersion}；最近构建目录：{lastOutputDirectory}。");
            EditorUtility.DisplayDialog("热更新构建完成", "已成功构建：\n" + string.Join("、", packages) + "\n\n可确认产物后，再点击“发布已构建产物”。", "好的");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Log("构建失败：" + exception.Message);
            EditorUtility.DisplayDialog("热更新构建失败", exception.Message + "\n\n详细堆栈请查看 Console。", "知道了");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Repaint();
        }
    }

    private void Publish(IReadOnlyList<string> packages)
    {
        logs.Clear();
        try
        {
            Log("开始发布已构建产物。");
            for (var index = 0; index < packages.Count; index++)
            {
                var packageName = packages[index];
                EditorUtility.DisplayProgressBar("热更新发布", $"发布到资源服务器：{packageName}", (float)index / packages.Count);
                var destinationDirectory = GetServerPackageDirectory(packageName);
                var builtPackageDirectory = GetBuildOutputDirectory(packageName);
                PublishDirectory(builtPackageDirectory, destinationDirectory);
                lastOutputDirectory = builtPackageDirectory;

                if (!keepLocalBuildOutput)
                {
                    DeleteDirectorySafely(builtPackageDirectory, "删除已成功发布的本地构建目录");
                }
            }

            SavePreferences();
            Log($"全部完成。资源包版本：{packageVersion}；服务器项目版本目录：{EffectiveProjectVersion}。");
            EditorUtility.DisplayDialog("热更新发布完成", "已成功发布：\n" + string.Join("、", packages), "好的");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Log("失败：" + exception.Message);
            EditorUtility.DisplayDialog("热更新发布失败", exception.Message + "\n\n详细堆栈请查看 Console。", "知道了");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Repaint();
        }
    }

    private void CompileAndCopyHotUpdateDll()
    {
        Log($"[代码] 编译 HybridCLR 热更新程序集（{targetPlatform}）。");
        CompileDllCommand.CompileDll(targetPlatform);

        var projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrEmpty(projectRoot))
        {
            throw new InvalidOperationException("无法确定 Unity 项目根目录。");
        }

        var hotUpdateOutputDirectory = SettingsUtil.GetHotUpdateDllsOutputDirByTarget(targetPlatform);
        var sourceDllPath = Path.Combine(
            Path.IsPathRooted(hotUpdateOutputDirectory) ? hotUpdateOutputDirectory : Path.Combine(projectRoot, hotUpdateOutputDirectory),
            "HotUpdate.dll");
        if (!File.Exists(sourceDllPath))
        {
            throw new FileNotFoundException("HybridCLR 编译完成后没有找到 HotUpdate.dll。", sourceDllPath);
        }

        var destinationBytesPath = Path.Combine(projectRoot, HotUpdateBytesAssetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(destinationBytesPath) ?? throw new InvalidOperationException("Code 输出目录无效。"));
        File.Copy(sourceDllPath, destinationBytesPath, true);
        AssetDatabase.ImportAsset(HotUpdateBytesAssetPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        Log("[代码] 已更新 " + HotUpdateBytesAssetPath + "。");
    }

    private string BuildPackage(string packageName)
    {
        Log("构建包：" + packageName + "，版本：" + packageVersion);

        var parameters = new ScriptableBuildParameters
        {
            BuildOutputRoot = BundleBuilderHelper.GetDefaultBuildOutputRoot(),
            BundledFileRoot = BundleBuilderHelper.GetStreamingAssetsRoot(),
            BuildPipeline = BuildPipelineName,
            BuildBundleType = (int)EBundleType.AssetBundle,
            BuildTarget = targetPlatform,
            PackageName = packageName,
            PackageVersion = packageVersion,
            EnableSharePackRule = true,
            VerifyBuildingResult = true,
            FileNameStyle = BundleBuilderSetting.GetPackageFileNameStyle(packageName, BuildPipelineName),
            BundledCopyOption = bundledCopyOption,
            BundledCopyParams = BundleBuilderSetting.GetPackageBundledCopyParams(packageName, BuildPipelineName),
            CompressOption = compressionOption,
            ClearBuildCacheFiles = BundleBuilderSetting.GetPackageClearBuildCache(packageName, BuildPipelineName),
            UseAssetDependencyDB = BundleBuilderSetting.GetPackageUseAssetDependencyDB(packageName, BuildPipelineName),
            BundleEncryptor = CreateConfiguredService<IBundleEncryptor>(
                BundleBuilderSetting.GetPackageBundleEncryptorClassName(packageName, BuildPipelineName)),
            ManifestEncryptor = CreateConfiguredService<IManifestEncryptor>(
                BundleBuilderSetting.GetPackageManifestEncryptorClassName(packageName, BuildPipelineName)),
            ManifestDecryptor = CreateConfiguredService<IManifestDecryptor>(
                BundleBuilderSetting.GetPackageManifestDecryptorClassName(packageName, BuildPipelineName)),
            BuiltinShadersBundleName = GetBuiltinShadersBundleName(packageName),
        };

        var buildResult = new ScriptableBuildPipeline().Run(parameters, true);
        if (!buildResult.Success)
        {
            throw new InvalidOperationException($"YooAsset 构建失败：{packageName}\n{buildResult.ErrorInfo}");
        }

        var outputDirectory = buildResult.OutputPackageDirectory;
        if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException($"YooAsset 构建成功但找不到输出目录：{outputDirectory}");
        }

        lastOutputDirectory = outputDirectory;
        Log("构建完成：" + outputDirectory);
        return outputDirectory;
    }

    private static T CreateConfiguredService<T>(string className) where T : class
    {
        var serviceType = EditorAssemblyUtility.GetAssignableTypes(typeof(T))
            .FirstOrDefault(type => string.Equals(type.FullName, className, StringComparison.Ordinal));
        if (serviceType == null)
        {
            throw new InvalidOperationException($"找不到 YooAsset 构建服务：{className}");
        }

        return Activator.CreateInstance(serviceType) as T
               ?? throw new InvalidOperationException($"无法创建 YooAsset 构建服务：{className}");
    }

    private static string GetBuiltinShadersBundleName(string packageName)
    {
        var uniqueBundleName = BundleCollectorSettingData.Setting.UniqueBundleName;
        var packRuleResult = DefaultBundlePackRule.CreateShadersPackRuleResult();
        return packRuleResult.GetBundleName(packageName, uniqueBundleName);
    }

    private void PublishDirectory(string sourceDirectory, string destinationDirectory)
    {
        var sourceFullPath = Path.GetFullPath(sourceDirectory);
        if (!Directory.Exists(sourceFullPath))
        {
            throw new DirectoryNotFoundException("待发布的构建目录不存在：" + sourceFullPath);
        }

        var serverRootFullPath = Path.GetFullPath(serverRoot);
        var destinationFullPath = Path.GetFullPath(destinationDirectory);
        EnsurePathIsInsideRoot(destinationFullPath, serverRootFullPath);

        var parentDirectory = Directory.GetParent(destinationFullPath)?.FullName;
        if (string.IsNullOrEmpty(parentDirectory))
        {
            throw new InvalidOperationException("服务器目标目录无效：" + destinationFullPath);
        }

        Directory.CreateDirectory(parentDirectory);
        var stagingDirectory = Path.Combine(parentDirectory, "." + Path.GetFileName(destinationFullPath) + ".uploading-" + Guid.NewGuid().ToString("N"));
        try
        {
            Log("复制到服务器临时目录：" + stagingDirectory);
            CopyDirectory(sourceFullPath, stagingDirectory);

            if (Directory.Exists(destinationFullPath))
            {
                Log("清空旧服务器版本目录：" + destinationFullPath);
                Directory.Delete(destinationFullPath, true);
            }

            Directory.Move(stagingDirectory, destinationFullPath);
            Log("发布完成：" + destinationFullPath);
        }
        catch
        {
            if (Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, true);
            }

            throw;
        }
    }

    private string GetServerPackageDirectory(string packageName)
    {
        return Path.Combine(serverRoot, serverProjectName, serverPlatformFolder, packageName, EffectiveProjectVersion);
    }

    private string GetBuildOutputDirectory(string packageName)
    {
        return Path.Combine(
            BundleBuilderHelper.GetDefaultBuildOutputRoot(),
            targetPlatform.ToString(),
            packageName,
            packageVersion);
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        var sourceInfo = new DirectoryInfo(sourceDirectory);
        Directory.CreateDirectory(destinationDirectory);

        foreach (var file in sourceInfo.GetFiles())
        {
            File.Copy(file.FullName, Path.Combine(destinationDirectory, file.Name), true);
        }

        foreach (var directory in sourceInfo.GetDirectories())
        {
            CopyDirectory(directory.FullName, Path.Combine(destinationDirectory, directory.Name));
        }
    }

    private void DeleteDirectorySafely(string directoryPath, string operationName)
    {
        var projectRoot = Path.GetFullPath(Directory.GetParent(Application.dataPath)?.FullName ?? throw new InvalidOperationException("项目根目录无效。"));
        var buildRoot = Path.GetFullPath(BundleBuilderHelper.GetDefaultBuildOutputRoot());
        var fullDirectoryPath = Path.GetFullPath(directoryPath);
        EnsurePathIsInsideRoot(fullDirectoryPath, buildRoot);
        EnsurePathIsInsideRoot(fullDirectoryPath, projectRoot);

        if (Directory.Exists(fullDirectoryPath))
        {
            Log(operationName + "：" + fullDirectoryPath);
            Directory.Delete(fullDirectoryPath, true);
        }
    }

    private static void EnsurePathIsInsideRoot(string candidatePath, string rootPath)
    {
        var normalizedRoot = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedCandidate = Path.GetFullPath(candidatePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!normalizedCandidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"安全检查失败：目标路径不在允许根目录内。\n目标：{candidatePath}\n根目录：{rootPath}");
        }
    }

    private static ECompressOption GetValidEnumValue(int rawValue, ECompressOption fallback)
    {
        return Enum.IsDefined(typeof(ECompressOption), rawValue)
            ? (ECompressOption)rawValue
            : fallback;
    }

    private static EBundledCopyOption GetValidEnumValue(int rawValue, EBundledCopyOption fallback)
    {
        return Enum.IsDefined(typeof(EBundledCopyOption), rawValue)
            ? (EBundledCopyOption)rawValue
            : fallback;
    }

    private static BuildTarget ParseBuildTarget(string buildTargetName)
    {
        if (Enum.TryParse(buildTargetName, out BuildTarget parsedTarget) &&
            SupportedBuildTargets.Contains(parsedTarget))
        {
            return parsedTarget;
        }

        return BuildTarget.StandaloneWindows64;
    }

    private static string GetDefaultServerPlatformFolder(BuildTarget buildTarget)
    {
        switch (buildTarget)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                return "PC";
            case BuildTarget.StandaloneOSX:
                return "Mac";
            case BuildTarget.StandaloneLinux64:
                return "Linux";
            case BuildTarget.Android:
                return "Android";
            case BuildTarget.iOS:
                return "iOS";
            case BuildTarget.WebGL:
                return "WebGL";
            default:
                return buildTarget.ToString();
        }
    }

    private static bool IsSingleDirectoryName(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
               && value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
               && value.IndexOf(Path.DirectorySeparatorChar) < 0
               && value.IndexOf(Path.AltDirectorySeparatorChar) < 0
               && value != "."
               && value != "..";
    }

    private void SavePreferences()
    {
        EditorPrefs.SetBool(PreferencesPrefix + "IncludeCode", includeCodeHotUpdate);
        EditorPrefs.SetBool(PreferencesPrefix + "UseCurrentProjectVersion", useCurrentProjectVersion);
        EditorPrefs.SetBool(PreferencesPrefix + "KeepBuildOutput", keepLocalBuildOutput);
        EditorPrefs.SetInt(PreferencesPrefix + "CompressionOption", (int)compressionOption);
        EditorPrefs.SetInt(PreferencesPrefix + "BundledCopyOption", (int)bundledCopyOption);
        EditorPrefs.SetString(PreferencesPrefix + "PackageVersion", packageVersion ?? string.Empty);
        EditorPrefs.SetString(PreferencesPrefix + "ManualProjectVersion", manualProjectVersion ?? string.Empty);
        EditorPrefs.SetString(PreferencesPrefix + "ServerRoot", serverRoot ?? string.Empty);
        EditorPrefs.SetString(PreferencesPrefix + "ServerProject", serverProjectName ?? string.Empty);
        EditorPrefs.SetString(PreferencesPrefix + "BuildTarget", targetPlatform.ToString());
        EditorPrefs.SetString(PreferencesPrefix + "ServerPlatformFolder", serverPlatformFolder ?? string.Empty);
        foreach (var packageName in PackageNames)
        {
            EditorPrefs.SetBool(PreferencesPrefix + "Package." + packageName, selectedPackages.TryGetValue(packageName, out var selected) && selected);
        }

        if (profile != null)
        {
            profile.includeCodeHotUpdate = includeCodeHotUpdate;
            profile.useCurrentProjectVersion = useCurrentProjectVersion;
            profile.keepLocalBuildOutput = keepLocalBuildOutput;
            profile.compressionOption = (int)compressionOption;
            profile.bundledCopyOption = (int)bundledCopyOption;
            profile.packageVersion = packageVersion;
            profile.manualProjectVersion = manualProjectVersion;
            profile.serverRoot = serverRoot;
            profile.serverProjectName = serverProjectName;
            profile.buildTargetName = targetPlatform.ToString();
            profile.serverPlatformFolder = serverPlatformFolder;
            profile.publishDefaultPackage = selectedPackages["DefaultPackage"];
            profile.publishScene = selectedPackages["Scene"];
            profile.publishCharacter = selectedPackages["Character"];
            profile.publishUIPrefab = selectedPackages["UIPrefab"];
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
    }

    private void Log(string message)
    {
        var line = "[HotUpdatePublish] " + message;
        logs.Add(line);
        Debug.Log(line);
    }
}
