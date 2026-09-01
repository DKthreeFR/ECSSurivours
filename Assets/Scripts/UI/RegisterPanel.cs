using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>注册面板：校验确认密码后提交，最终校验仍由服务端负责。</summary>
public sealed class RegisterPanel : MonoBehaviour
{
    [SerializeField]private TMP_InputField userNameInput;
    [SerializeField]private TMP_InputField accountInput;
    [SerializeField]private TMP_InputField passwordInput;
    [SerializeField]private TMP_InputField confirmPasswordInput;
    [SerializeField]private TextMeshProUGUI tipText;
    [SerializeField]private Button registerButton;
    [SerializeField]private Button closeButton;
    private bool submitting;

    private void Awake()
    {
        userNameInput = Find<TMP_InputField>("UserNameInputField");
        accountInput = Find<TMP_InputField>("AccountnputField");
        passwordInput = Find<TMP_InputField>("PasswordInputField");
        confirmPasswordInput = Find<TMP_InputField>("ConfirmPasswordInputField");
        tipText = Find<TextMeshProUGUI>("TipText");
        registerButton = Find<Button>("RegisterButton");
        closeButton = Find<Button>("CloseButton");
        registerButton?.onClick.AddListener(OnRegisterClicked);
        closeButton?.onClick.AddListener(BackToLogin);
    }

    private void OnDestroy()
    {
        registerButton?.onClick.RemoveListener(OnRegisterClicked);
        closeButton?.onClick.RemoveListener(BackToLogin);
    }

    private void OnRegisterClicked() => RegisterAsync().Forget();

    private async UniTaskVoid RegisterAsync()
    {
        if (submitting) return;
        var userName = userNameInput?.text.Trim() ?? string.Empty;
        var account = accountInput?.text.Trim() ?? string.Empty;
        var password = passwordInput?.text ?? string.Empty;
        var confirm = confirmPasswordInput?.text ?? string.Empty;
        if (password != confirm)
        {
            SetTip("两次输入的密码不一致。");
            return;
        }

        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsConnected)
        {
            SetTip("服务器连接尚未建立。");
            return;
        }

        submitting = true;
        if (registerButton != null) registerButton.interactable = false;
        try
        {
            using var response = await network.RegisterAccount(userName, account, password);
            if (response == null) SetTip("注册失败，请检查网络连接。");
            else if (response.ErrorCode != 0) SetTip(AccountUiErrorText.Get(response.ErrorCode));
            else
            {
                network.SetAccountIdentity(response.AccountId, response.UserName);
                UIManager.Instance?.HidePanel(UiPanelId.Register);
                UIManager.Instance?.ShowPanel(UiPanelId.Lobby);
            }
        }
        catch (System.Exception exception)
        {
            SetTip("注册失败，请检查网络连接。");
            Debug.LogWarning($"[Account] Register exception: {exception.Message}");
        }
        finally
        {
            submitting = false;
            if (registerButton != null) registerButton.interactable = true;
        }
    }

    private void BackToLogin()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Register);
        UIManager.Instance?.ShowPanel(UiPanelId.Login);
    }

    private void SetTip(string value)
    {
        if (tipText == null) tipText = Find<TextMeshProUGUI>("TipText");
        if (tipText != null) tipText.text = value;
    }

    private T Find<T>(string nodeName) where T : Component
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
            if (child.name == nodeName) return child.GetComponent<T>();
        return null;
    }
}
