#if FANTASY_UNITY
using UnityEngine;

/// <summary>
/// 联机敌人轨迹显示开关。
/// 挂到 GameScene 的 Navigation 或其他场景对象上，在 Inspector 打开 Show Trajectories。
/// 显示的是服务端位置快照经过客户端插值后的实际轨迹，不参与敌人移动。
/// </summary>
public sealed class NetworkEnemyPathDebugView : MonoBehaviour
{
    public static NetworkEnemyPathDebugView Instance { get; private set; }

    [Header("Network Enemy Path Debug")]
    [Tooltip("显示服务端下发的远端敌人未来预测轨迹。")]
    [SerializeField] private bool showTrajectories;

    [Tooltip("同时显示的敌人轨迹数量上限。")]
    [Min(1)]
    [SerializeField] private int maxDisplayedPaths = 128;

    [SerializeField] private Color pathColor = new(0.2f, 0.85f, 1f, 0.9f);

    [Min(0.01f)]
    [SerializeField] private float lineWidth = 0.06f;

    [Min(0f)]
    [SerializeField] private float heightOffset = 0.08f;

    public bool ShowTrajectories => showTrajectories;
    public int MaxDisplayedPaths => maxDisplayedPaths;
    public Color PathColor => pathColor;
    public float LineWidth => lineWidth;
    public float HeightOffset => heightOffset;

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
#endif
