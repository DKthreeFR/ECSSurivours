using System.Collections.Generic;
using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// UI 视图的懒加载器：第一次请求时实例化，隐藏时只禁用对象并保留缓存。
//
// 这里的“懒加载”主要指延迟加载和延迟实例化：面板预制体不需要一开始存在于场景中，
// 只有调用 GetOrCreate 或 GetOrCreateGameObjectAsync 时才会生成运行时对象。
// 异步版本由 UIManager 注入 YooAsset 加载委托，加载器本身不依赖具体资源系统。
//
// 默认采用缓存策略：隐藏只 SetActive(false)，再次显示直接复用；
// 只有调用 Release 或 ReleaseAll 时才真正 Destroy 对象。
public sealed class UiLazyViewLoader
{
    // 所有运行时 UI 实例的父节点，通常应当是 Canvas 下的 RuntimeUIRoot。
    private readonly Transform root;
    // 用稳定的 UiPanelId 找到已经创建的 View，避免依赖 GameObject 名称。
    private readonly Dictionary<UiPanelId, Component> instances =
        new Dictionary<UiPanelId, Component>();

    // loader 不负责创建根节点，只接收 UIManager 准备好的根节点。
    public UiLazyViewLoader(Transform root)
    {
        this.root = root;
    }

    // 获取已经缓存的 View；如果不存在则从 prefab 实例化一次。
    public TView GetOrCreate<TView>(UiPanelId panelId, TView prefab)
        where TView : Component
    {
        // 没有预制体或根节点时不创建对象，允许面板尚未制作时安全运行。
        if (prefab == null || root == null)
        {
            return null;
        }

        // 已经创建过的 View 只需要重新激活，不重复 Instantiate。
        if (instances.TryGetValue(panelId, out var cached) && cached != null)
        {
            cached.gameObject.SetActive(true);
            return cached as TView;
        }

        // 第一次使用时才创建 UI 对象，并放入统一运行时根节点。
        var instance = UnityEngine.Object.Instantiate(prefab, root);
        instance.gameObject.SetActive(true);
        instances[panelId] = instance;
        return instance;
    }

    // 异步加载版本：资源由调用方通过 YooAsset 获取，加载器只负责实例化和缓存。
    // 这样 View 层不需要知道资源来自哪个包，也不需要直接依赖 YooAsset。
    public async UniTask<GameObject> GetOrCreateGameObjectAsync(
        UiPanelId panelId,
        Func<UniTask<GameObject>> prefabLoader)
    {
        if (root == null || prefabLoader == null)
        {
            return null;
        }

        if (instances.TryGetValue(panelId, out var cached) && cached != null)
        {
            cached.gameObject.SetActive(true);
            return cached.gameObject;
        }

        var prefab = await prefabLoader();
        if (prefab == null)
        {
            return null;
        }

        var instance = UnityEngine.Object.Instantiate(prefab, root, false);
        instance.SetActive(true);
        instances[panelId] = instance.transform;
        return instance;
    }

    // 隐藏但保留缓存，适合会频繁打开的面板，例如升级选卡。
    public void Hide(UiPanelId panelId)
    {
        if (instances.TryGetValue(panelId, out var instance) && instance != null)
        {
            instance.gameObject.SetActive(false);
        }
    }

    // 释放单个面板，适合场景切换或不再使用的临时 UI。
    public void Release(UiPanelId panelId)
    {
        if (!instances.TryGetValue(panelId, out var instance))
        {
            return;
        }

        if (instance != null)
        {
            UnityEngine.Object.Destroy(instance.gameObject);
        }

        instances.Remove(panelId);
    }

    // 释放所有运行时 UI，通常由 UIManager 在销毁或场景退出时调用。
    public void ReleaseAll()
    {
        foreach (var instance in instances.Values)
        {
            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance.gameObject);
            }
        }

        instances.Clear();
    }
}
