using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// MainScene 的开始按钮。
// 按钮不直接调用 Unity SceneManager，而是统一走 YooAssetManager 的场景加载接口。
public sealed class MainMenuStartButton : MonoBehaviour
{
    [SerializeField] private Button startButton;
    [SerializeField] private string scenePackageName = "Scene";
    [SerializeField] private string gameSceneAddress = "GameScene";

    private bool isLoading;

    private void Awake()
    {
        startButton ??= GetComponent<Button>();
        startButton?.onClick.AddListener(OnStartClicked);
    }

    private void OnDestroy()
    {
        startButton?.onClick.RemoveListener(OnStartClicked);
    }

    private void OnStartClicked()
    {
        if (!isLoading)
        {
            LoadGameSceneAsync().Forget();
        }
    }

    private async UniTaskVoid LoadGameSceneAsync()
    {
        isLoading = true;
        if (startButton != null) startButton.interactable = false;

        try
        {
            await UniTask.WaitUntil(() => AssetLauncher.IsReady || AssetLauncher.IsFailed);
            if (AssetLauncher.IsFailed)
            {
                Debug.LogError("资源系统启动失败，无法加载游戏场景。");
                return;
            }

            await YooAssetManager.LoadSceneAsync(scenePackageName, gameSceneAddress);
        }
        finally
        {
            isLoading = false;
            if (startButton != null && gameObject.scene.IsValid())
            {
                startButton.interactable = true;
            }
        }
    }
}
