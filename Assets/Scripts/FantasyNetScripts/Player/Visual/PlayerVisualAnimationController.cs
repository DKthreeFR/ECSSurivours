using UnityEngine;

/// <summary>
/// 根据角色视觉根节点的实际位移切换 Idle 和 Run。
/// Animator 使用 bool 参数 IsMoveing（与当前 Animator Controller 的拼写保持一致）。
/// </summary>
public sealed class PlayerVisualAnimationController : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private string movingParameter = "IsMoveing";
    [SerializeField] private float moveThreshold = 0.001f;
    [SerializeField] private float checkInterval = 0.3f;

    private Vector3 previousPosition;
    private bool hasPreviousPosition;
    private int movingParameterHash;
    private float checkTimer;

    private void Awake()
    {
        animator ??= GetComponentInChildren<Animator>();
        movingParameterHash = Animator.StringToHash(movingParameter);
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        hasPreviousPosition = true;
        checkTimer = Mathf.Max(0.01f, checkInterval);
        SetMoving(false);
    }

    private void LateUpdate()
    {
        if (animator == null)
        {
            return;
        }

        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f)
        {
            return;
        }

        checkTimer = Mathf.Max(0.01f, checkInterval);

        // PlayerVisualPresenter 会在 Update 中同步 ECS 位置；这里读取最终视觉位置。
        var currentPosition = transform.position;
        if (hasPreviousPosition)
        {
            var movedDistanceSquared = (currentPosition - previousPosition).sqrMagnitude;
            SetMoving(movedDistanceSquared > moveThreshold * moveThreshold);
        }

        previousPosition = currentPosition;
        hasPreviousPosition = true;
    }

    private void SetMoving(bool isMoving)
    {
        if (animator != null)
        {
            animator.SetBool(movingParameterHash, isMoving);
        }
    }
}
