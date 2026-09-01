using UnityEngine;

/// <summary>
/// 让世界空间 UI 始终朝向当前摄像机。
/// </summary>
public sealed class WorldSpaceCanvasBillboard : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    [Tooltip("是否只绕 Y 轴旋转。角色头顶名字通常建议关闭。")]
    [SerializeField] private bool lockVerticalRotation = false;

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera == null)
        {
            return;
        }

        // 从摄像机指向 UI 的反方向作为 Canvas 的 forward。
        // 这样可以兼容 Unity 世界空间 Canvas 默认的朝向。
        var direction = transform.position - targetCamera.transform.position;

        if (lockVerticalRotation)
        {
            direction.y = 0f;
        }

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }
}