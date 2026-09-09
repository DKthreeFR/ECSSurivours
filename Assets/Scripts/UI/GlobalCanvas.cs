using UnityEngine;
using TMPro;

public class GlobalCanvas : MonoBehaviour
{
  private static GlobalCanvas _instance;
  public static GlobalCanvas Instance => _instance;

  // 主字体本身只预置了少量字符；中文实际由 fallbackFontAsset 的动态图集提供。
  // 两者作为 GlobalCanvas 的直接引用，确保随 UIPrefab 包常驻，不能跟随 GameScene 卸载。
  [SerializeField] private TMP_FontAsset primaryFontAsset;
  [SerializeField] private TMP_FontAsset fallbackFontAsset;

    /// <summary>
    /// 让全局 Canvas 跨场景保留，并修正旧场景序列化中可能遗留的零缩放。
    /// </summary>
    private void Awake()
    {
        if (_instance != null)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
  
        DontDestroyOnLoad(gameObject);

        if (transform.localScale == Vector3.zero)
        {
            transform.localScale = Vector3.one;
        }

        // 预制体中的字体关系本应已配置；运行时再确认一次，避免资源包中出现
        // 主字体与后备字体被拆分加载时，TMP 失去中文后备字库。
        if (primaryFontAsset != null && fallbackFontAsset != null &&
            !primaryFontAsset.fallbackFontAssetTable.Contains(fallbackFontAsset))
        {
            primaryFontAsset.fallbackFontAssetTable.Add(fallbackFontAsset);
        }
    }
}
