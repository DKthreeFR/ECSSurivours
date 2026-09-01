using UnityEngine;

/// <summary>
/// 单机 A* 路径可视化开关。
///
/// 把脚本挂到 GameScene 中的 Navigation 对象（或任意场景对象）上，
/// 在 Inspector 中打开 Show Paths 即可显示敌人的实时寻路路径。
/// 这是调试显示，不参与寻路计算，默认关闭。
/// </summary>
public sealed class SinglePlayerAStarDebugView : MonoBehaviour
{
    // ECS 调试系统通过这个静态入口找到场景中的开关配置。
    public static SinglePlayerAStarDebugView Instance { get; private set; }

    [Header("A* 调试显示")]
    [Tooltip("打开后显示单机敌人的当前 A* 路径。")]
    [SerializeField] private bool showPaths;

    [Tooltip("同时显示的路径数量上限，避免调试线过多影响编辑器性能。")]
    [Min(1)]
    [SerializeField] private int maxDisplayedPaths = 256;

    [SerializeField] private Color pathColor = new(1f, 0.75f, 0.1f, 0.9f);
    [Min(0.01f)]
    [SerializeField] private float lineWidth = 0.06f;

    // 使用只读属性，避免 ECS 系统直接修改 Inspector 配置。
    public bool ShowPaths => showPaths;
    public int MaxDisplayedPaths => maxDisplayedPaths;
    public Color PathColor => pathColor;
    public float LineWidth => lineWidth;

    private void OnEnable()
    {
        // 场景启用时注册自己；同一时间只应有一个调试配置对象。
        Instance = this;
    }

    private void OnDisable()
    {
        // 场景卸载或对象禁用时解除注册，避免系统继续访问失效对象。
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
