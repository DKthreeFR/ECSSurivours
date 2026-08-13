using Unity.Cinemachine;
using UnityEngine;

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