using UnityEngine;

public class GlobalCanvas : MonoBehaviour
{
  private static GlobalCanvas _instance;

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
    }
}
