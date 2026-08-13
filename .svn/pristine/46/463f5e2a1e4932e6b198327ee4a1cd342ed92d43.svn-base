using Unity.Cinemachine;
using UnityEngine;

//摄像机目标单例 这个空物体跟随玩家 而摄像机跟着这个空物体
public class CameraTargetSingleton : MonoBehaviour
{
  public static CameraTargetSingleton Instance;
  public void Awake()
  {
    if (Instance != null)
    {
      Destroy(gameObject);
      return;
    }
    Instance = this;
  }
}