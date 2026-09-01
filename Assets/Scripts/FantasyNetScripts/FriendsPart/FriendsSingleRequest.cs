#if FANTASY_UNITY
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友申请条目，负责接受或拒绝申请。</summary>
public sealed class FriendsSingleRequest : MonoBehaviour
{
    // 申请来源账号 ID，接受或拒绝时回传给服务端。
    private long accountId;
    [SerializeField] private TMP_Text text;
    [SerializeField] private Button agreeButton;
    [SerializeField] private Button disagreeButton;

    public void Configure(NetworkFriendRequestSnapshot data)
    {
        // 显示申请人名称，并把两个按钮绑定到同一处理方法。
        accountId = data.AccountId;
    if (text == null)
    {
        text = Find("FriendsSingleRequestText")?.GetComponent<TMP_Text>();
    }
        if (text != null) text.text = data.UserName;
        //防御性检测
    if (agreeButton == null)
    {
        agreeButton = ButtonAt("AgreeButton");
    }
    if (disagreeButton == null)
    {
        disagreeButton = ButtonAt("DisagreeButton");
    }
        agreeButton?.onClick.AddListener(() => RespondAsync(true));
        disagreeButton?.onClick.AddListener(() => RespondAsync(false));
    }

    private async void RespondAsync(bool accept)
    {
        // 服务端会再次校验申请是否存在，并更新双方好友关系。
        var network = FantasyNetworkManager.Instance;
        if (network == null) return;
        using var response = await network.RespondFriend(accountId, accept);
        if (response != null && response.ErrorCode != 0) TipPanel.Show($"处理申请失败：{response.ErrorCode}");
    }

    private Transform Find(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
            if (child.name == objectName) return child;
        return null;
    }

    private Button ButtonAt(string objectName) => Find(objectName)?.GetComponent<Button>();
}
#endif
