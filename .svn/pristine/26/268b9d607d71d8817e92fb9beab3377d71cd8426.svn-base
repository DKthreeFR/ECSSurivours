using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>登录面板：只收集输入并展示结果，账号验证由服务端完成。</summary>
public sealed class LoginPanel : MonoBehaviour
{
    [SerializeField]private TMP_InputField accountInput;
    [SerializeField]private TMP_InputField passwordInput;
    [SerializeField]private TextMeshProUGUI tipText;
    [SerializeField]private Button loginButton;
    [SerializeField]private Button registerButton;
    [SerializeField]private Button closeButton;
    private bool submitting;

    private void Awake()
    {
        accountInput = Find<TMP_InputField>("AccountnputField");
        passwordInput = Find<TMP_InputField>("PasswordInputField");
        tipText = Find<TextMeshProUGUI>("TipText");
        loginButton = Find<Button>("LoginInButton");
        registerButton = Find<Button>("GoToRegisterButton");
        closeButton = Find<Button>("CloseButton");
        loginButton?.onClick.AddListener(OnLoginClicked);
        registerButton?.onClick.AddListener(GoToRegister);
        closeButton?.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        loginButton?.onClick.RemoveListener(OnLoginClicked);
        registerButton?.onClick.RemoveListener(GoToRegister);
        closeButton?.onClick.RemoveListener(Close);
    }

    private void OnLoginClicked() => LoginAsync().Forget();

    private async UniTaskVoid LoginAsync()
    {
        if (submitting) return;
        var account = accountInput?.text.Trim() ?? string.Empty;
        var password = passwordInput?.text ?? string.Empty;
        if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(password))
        {
            SetTip("请输入账号和密码。");
            return;
        }

        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsConnected)
        {
            SetTip("服务器连接尚未建立。");
            return;
        }

        submitting = true;
        if (loginButton != null) loginButton.interactable = false;
        try
        {
            using var response = await network.LoginAccount(account, password);
            if (response == null) SetTip("登录失败，请检查网络连接。");
            else if (response.ErrorCode != 0) SetTip(AccountUiErrorText.Get(response.ErrorCode));
            else
            {
                UIManager.Instance?.HidePanel(UiPanelId.Login);
                UIManager.Instance?.ShowPanel(UiPanelId.Lobby);
            }
        }
        catch (System.Exception exception)
        {
            SetTip("登录失败，请检查网络连接。");
            Debug.LogWarning($"[Account] Login exception: {exception.Message}");
        }
        finally
        {
            submitting = false;
            if (loginButton != null) loginButton.interactable = true;
        }
    }

    private void GoToRegister()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Login);
        UIManager.Instance?.ShowPanel(UiPanelId.Register);
    }

    private void Close()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Login);
        UIManager.Instance?.ShowPanel(UiPanelId.MainMenu);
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

public static class AccountUiErrorText
{
    public static string Get(uint code) => code switch
    {
        11001 => "账号、用户名或密码格式不正确。",
        11002 => "账号名已注册。",
        11003 => "账号不存在。",
        11004 => "密码错误。",
        11005 => "服务器数据库暂时不可用。",
        _ => $"账号操作失败（{code}）。"
    };
}
