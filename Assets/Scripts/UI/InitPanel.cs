using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using static YooAssetManager;


public class InitPanel : MonoBehaviour
{
  [SerializeField] private Button CloseButton;
  [SerializeField] private TextMeshProUGUI InitText;
  void Awake()
  {
    YooAssetManager.UpdateProgressChanged += OnUpdateProgressChanged;
  }
  void Start()
  {
    CloseButton.onClick.AddListener(Close);
  }

  private void Close()
  {
    YooAssetManager.UpdateProgressChanged -= OnUpdateProgressChanged;
    UIManager.Instance.HideInitPanel();
  }

  private void OnUpdateProgressChanged(YooAssetManager.UpdateProgress state)
  {
    switch (state.Stage)
    {
      case  UpdateStage.Initializing:
        InitText.text = "初始化中...";
        break;
      case UpdateStage.CheckingVersion:
        InitText.text = "检查版本中...";
        break;
      case UpdateStage.Completed:
        InitText.text = "初始化完成";
        break;
      case UpdateStage.PreparingDownload:
        InitText.text = "准备下载中...";
        break;
      case UpdateStage.Downloading:
        InitText.text = $"下载中... {state.Progress * 100:F2}%";
        break;
      case UpdateStage.Failed:
        InitText.text = "初始化失败";
        break;
      default:
        InitText.text = "未知状态";
        break;
    }
  }
}

        // Debug.Log(
        //     $"阶段={state.Stage}, " +
        //     $"资源包={state.CurrentPackageName}, " +
        //     $"进度={state.Progress:P0}, " +
        //     $"字节={state.DownloadedBytes}/{state.TotalDownloadBytes}, " +
        //     $"文件={state.CompletedDownloadCount}/{state.TotalDownloadCount}, " +
        //     $"错误={state.ErrorMessage}");
