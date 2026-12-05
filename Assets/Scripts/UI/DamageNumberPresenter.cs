using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>只负责飘字表现；一个更新循环和对象池服务全部目标，不修改战斗状态。</summary>
[DisallowMultipleComponent]
public sealed class DamageNumberPresenter : MonoBehaviour
{
    public static DamageNumberPresenter Instance { get; private set; }
    [SerializeField] private TextMeshProUGUI template;
    [SerializeField, Min(0.1f)] private float lifetime = 0.7f;
    [SerializeField] private float anchorHeight = 1.3f;
    [SerializeField] private float riseDistance = 65f;
    private const int MaximumVisible = 256;
    private readonly Queue<TextMeshProUGUI> pool = new Queue<TextMeshProUGUI>();
    private readonly List<Number> active = new List<Number>(MaximumVisible);
    private RectTransform root;
    private Camera targetCamera;
    private bool inGame;
    private int spawnIndex;
#if FANTASY_UNITY
    private int networkVersion;
#endif

    private struct Number
    {
        public TextMeshProUGUI Text;
        public Vector3 Anchor;
        public float Drift;
        public float Age;//该飘字的生存时间
    }

    /// <summary>初始化单例和文字对象池，并订阅场景事件以管理飘字的显示状态。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        root = (RectTransform)transform;
        template.gameObject.SetActive(false);
        for (var i = 0; i < 32; i++)
            pool.Enqueue(Instantiate(template, root));
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
        inGame = SceneManager.GetSceneByName("GameScene").isLoaded;
    }

    /// <summary>检查伤害和显示位置，从对象池取出文字，开始播放一次伤害飘字。</summary>
    public void Show(DamageNumberEvent damage)
    {
        SynchronizeNetworkContext();
        if (!inGame || damage.Value <= 0f ||
            !Unity.Mathematics.math.all(Unity.Mathematics.math.isfinite(damage.Position)) ||
            !TryGetCamera())
            return;

        var anchor = (Vector3)damage.Position + Vector3.up * anchorHeight;
        if (!TryProject(anchor, out _))
            return;
        if (active.Count == MaximumVisible)
            Recycle(0);

        var text = pool.Count > 0 ? pool.Dequeue() : Instantiate(template, root);
        text.SetText("{0:0}", damage.Value);
        text.alpha = 1f;
        text.rectTransform.localScale = Vector3.one;
        text.gameObject.SetActive(true);
        var number = new Number
        {
            Text = text, Anchor = anchor,
            // 确定性的少量错位，不消耗游戏逻辑共用的 Unity 随机数序列。
            Drift = (spawnIndex++ % 5 - 2) * 12f
        };
        UpdateNumber(number);
        active.Add(number);
    }

    /// <summary>每帧推进所有飘字的动画，回收到期或无法显示的数字。</summary>
    private void LateUpdate()
    {
        SynchronizeNetworkContext();
        if (!inGame || !TryGetCamera())
        {
            Clear();
            return;
        }
        for (var i = active.Count - 1; i >= 0; i--)
        {
            var number = active[i];
            number.Age += Time.unscaledDeltaTime;
            if (number.Age >= lifetime || !UpdateNumber(number))
            {
                Recycle(i);
                continue;
            }
            active[i] = number;
        }
    }

    /// <summary>根据播放进度更新单个数字的位置、缩放和透明度；锚点不可见时返回 false。</summary>
    private bool UpdateNumber(Number number)
    {
        if (!TryProject(number.Anchor, out var position))
            return false;
        var progress = Mathf.Clamp01(number.Age / lifetime);
        number.Text.rectTransform.anchoredPosition = position +
            new Vector2(number.Drift * (0.4f + progress), riseDistance * progress);
        number.Text.rectTransform.localScale = Vector3.one *
            Mathf.Lerp(1.15f, 1f, Mathf.Clamp01(progress * 5f));
        number.Text.alpha = 1f - Mathf.InverseLerp(0.5f, 1f, progress);
        return true;
    }

    /// <summary>获取并缓存主相机，返回当前是否有可用于位置投影的相机。</summary>
    private bool TryGetCamera()
    {
        if (targetCamera == null || !targetCamera.isActiveAndEnabled)
            targetCamera = Camera.main;
        return targetCamera != null;
    }

    /// <summary>将世界锚点转换为飘字节点的 UI 局部坐标，过滤相机后方和屏幕外的锚点。</summary>
    private bool TryProject(Vector3 anchor, out Vector2 position)
    {
        var screen = targetCamera.WorldToScreenPoint(anchor);
        position = default;
        return screen.z > 0f && targetCamera.pixelRect.Contains(screen) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out position);
    }

    /// <summary>将所有正在播放的数字归还对象池，保留文字对象供后续复用。</summary>
    public void Clear()
    {
        for (var i = active.Count - 1; i >= 0; i--)
            Recycle(i);
    }

    /// <summary>隐藏指定数字并归还对象池，用末尾记录覆盖其位置后从活动列表移除。</summary>
    private void Recycle(int index)
    {
        var text = active[index].Text;
        text.gameObject.SetActive(false);
        pool.Enqueue(text);
        var last = active.Count - 1;
        active[index] = active[last];
        active.RemoveAt(last);
    }

    /// <summary>检测联机飘字版本变化，在离房或重开后清除旧对局中正在播放的数字。</summary>
    private void SynchronizeNetworkContext()
    {
#if FANTASY_UNITY
        var network = FantasyNetworkManager.Instance;
        var version = network != null ? network.DamageNumbersVersion : 0;
        if (networkVersion != version)
        {
            Clear();
            networkVersion = version;
        }
#endif
    }

    /// <summary>加载游戏场景后清理旧数字、重置相机缓存，并允许显示新飘字。</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "GameScene") return;
        Clear();
        targetCamera = null;
        inGame = true;
    }

    /// <summary>卸载游戏场景时停止显示飘字，回收活动数字并清除相机缓存。</summary>
    private void OnSceneUnloaded(Scene scene)
    {
        if (scene.name != "GameScene") return;
        inGame = false;
        Clear();
        targetCamera = null;
    }

    /// <summary>组件禁用时回收所有活动数字，避免保留未结束的飘字。</summary>
    private void OnDisable() => Clear();

    /// <summary>销毁时取消场景事件订阅，并释放当前实例持有的单例引用。</summary>
    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (Instance == this) Instance = null;
    }
}
