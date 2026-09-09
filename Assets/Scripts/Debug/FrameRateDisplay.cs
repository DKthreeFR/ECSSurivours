using TMPro;
using UnityEngine;

/// <summary>
/// 实时显示平均帧率。将本组件挂到带有 TextMeshProUGUI 的 UI 节点上即可使用。
/// </summary>
[DisallowMultipleComponent]
public sealed class FrameRateDisplay : MonoBehaviour
{
    [Header("显示目标")]
    [SerializeField] private TMP_Text frameRateText;

    [Header("刷新设置")]
    [Tooltip("每隔多少秒刷新一次显示。较长的采样窗口能让数字更稳定。")]
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.5f;
    [Tooltip("开启后不受 Time.timeScale 影响，暂停游戏时仍可统计 UI 帧率。")]
    [SerializeField] private bool useUnscaledTime = true;
    [SerializeField] private string prefix = "FPS: ";

    private float elapsedTime;
    private int frameCount;

    private void Awake()
    {
        // 常规用法是直接挂在 TMP 文本节点上，因此自动补齐引用。
        frameRateText ??= GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        elapsedTime = 0f;
        frameCount = 0;
    }

    private void Update()
    {
        var deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (deltaTime <= 0f) return;

        elapsedTime += deltaTime;
        frameCount++;
        if (elapsedTime < refreshInterval) return;

        var frameRate = frameCount / elapsedTime;
        if (frameRateText != null)
        {
            frameRateText.text = $"{prefix}{frameRate:0}";
        }

        elapsedTime = 0f;
        frameCount = 0;
    }
}
