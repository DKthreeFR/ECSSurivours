using UnityEngine;

/// <summary>
/// 挂在普通角色外观预制体根节点。
/// 它只控制表现层相对 ECS PlayerCore 的摆放，不会被 Baker 转换为实体组件。
/// </summary>
public sealed class CharacterVisualAuthoring : MonoBehaviour
{
    [Header("相对 PlayerCore 的表现偏移")]
    [Tooltip("当前 PlayerCore 使用角色中心坐标；模型根在脚底时通常填 (0, -1.02, 0)。")]
    public Vector3 PositionOffset = new(0f, -1.02f, 0f);

    [Tooltip("模型资源坐标轴不一致时才填写修正角度。正常导入并保持站立的模型填 (0, 0, 0)。")]
    public Vector3 RotationOffset;

    [Min(0.01f)]
    public float UniformScale = 1f;
}
