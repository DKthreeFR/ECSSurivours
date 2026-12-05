#if UNITY_EDITOR
using Unity.Scenes;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 编辑器中通过 YooAsset 加载 GameScene 时，恢复被场景资源包清空的 SubScene 编辑器引用。
/// 正式构建不包含此逻辑，SubScene 的构建产物仍由 Entities 场景构建流程负责。
/// </summary>
public static class GameSceneSubSceneEditorRecovery
{
    private const string GameSceneName = "GameScene";
    private const string SubSceneObjectName = "MoonEntityScene";
    private const string EntitySceneGuid = "3b82306903565884b9ec14509ac87430";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneLoaded()
    {
        // 禁用 Domain Reload 时静态事件仍可能保留，先移除再注册以避免重复处理。
        SceneManager.sceneLoaded -= RestoreSubSceneReference;
        SceneManager.sceneLoaded += RestoreSubSceneReference;
    }

    private static void RestoreSubSceneReference(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || scene.name != GameSceneName)
        {
            return;
        }

        var assetPath = AssetDatabase.GUIDToAssetPath(EntitySceneGuid);
        var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
        if (sceneAsset == null)
        {
            Debug.LogError($"无法恢复 GameScene 的 SubScene 引用：找不到 EntityScene（GUID: {EntitySceneGuid}）。");
            return;
        }

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var subScene in root.GetComponentsInChildren<SubScene>(true))
            {
                if (subScene.name != SubSceneObjectName || subScene.SceneAsset != null)
                {
                    continue;
                }

                // 属性设置器会更新 SceneGUID 并重建场景实体，等价于在 Inspector 中重新指定。
                subScene.SceneAsset = sceneAsset;
                Debug.Log($"已恢复 GameScene 的 SubScene 引用：{assetPath}");
            }
        }
    }
}
#endif
