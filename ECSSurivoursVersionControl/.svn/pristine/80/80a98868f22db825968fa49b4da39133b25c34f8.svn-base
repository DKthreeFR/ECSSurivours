using System.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
namespace TMG.Survivors
{
    public class GameUIController : MonoBehaviour
    {
        public static GameUIController Instance;

        [SerializeField] private TextMeshProUGUI _gemsCollectedText;
        [SerializeField] private GameObject _gameOverPanel;
        [SerializeField] private Button _quitButton;
        
        [SerializeField] private GameObject _pausePanel;
        [SerializeField] private Button _pauseResumeButton;
        [SerializeField] private Button _pauseQuitButton;

        private bool _isPaused = false;
        
        private void Awake()
        {
            if (Instance != null)
            {
                Debug.LogWarning("Warning: Multiple instances of GameUIController detected. Destroying new instance", Instance);
                return;
            }

            Instance = this;

            UpdateGemsCollectedText(0);
        }

        private void OnEnable()
        {
            _quitButton.onClick.AddListener(OnQuitButton);
            _pauseResumeButton.onClick.AddListener(OnResumeButton);
            _pauseQuitButton.onClick.AddListener(OnQuitButton);
        }

        private void OnDisable()
        {
            _quitButton.onClick.RemoveAllListeners();
            _pauseResumeButton.onClick.RemoveAllListeners();
            _pauseQuitButton.onClick.RemoveAllListeners();
        }

        private void Start()
        {
            _gameOverPanel.SetActive(false);
            _pausePanel.SetActive(false);
        }

        private void Update()
        {
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                ToggleGamePause();
            }
        }

        //切换暂停
        private void ToggleGamePause()
        {
            _isPaused = !_isPaused;
            _pausePanel.SetActive(_isPaused);
            SetEcsEnabled(!_isPaused);
        }
        //设置ECS系统是否启用 暂停时禁用ECS世界
        private void SetEcsEnabled(bool shouldEnable)
        {
          // World.DefaultGameObjectInjectionWorld：Unity 默认创建的 ECS World，可理解为所有 ECS 实体和系统运行的容器。
            var defaultWorld = World.DefaultGameObjectInjectionWorld;
            if (defaultWorld == null) return;
            // InitializationSystemGroup：每帧最早运行的 ECS 系统组，适合初始化、命令缓冲等。
            var initializationSystemGroup = defaultWorld.GetExistingSystemManaged<InitializationSystemGroup>();
            initializationSystemGroup.Enabled = shouldEnable;
            // SimulationSystemGroup：绝大多数游戏规则运行的系统组，今后的移动、敌人 AI、碰撞、拾取等通常都会放在这里。
            var simulationSystemGroup = defaultWorld.GetExistingSystemManaged<SimulationSystemGroup>();
            simulationSystemGroup.Enabled = shouldEnable;
        }

        public void UpdateGemsCollectedText(int gemsCollected)
        {
            _gemsCollectedText.text = $"{gemsCollected:N0}";
        }

        //等待1.5秒后显示游戏结束UI
        public void ShowGameOverUI()
        {
            StartCoroutine(ShowGameOverUICoroutine());
        }

        private IEnumerator ShowGameOverUICoroutine()
        {
            yield return new WaitForSeconds(1.5f);

            _gameOverPanel.SetActive(true);
        }
        
        private void OnResumeButton()
        {
            ToggleGamePause();
        }

        private void OnQuitButton()
        {
            SetEcsEnabled(true);
            SceneManager.LoadScene(0);
        }
    }
}