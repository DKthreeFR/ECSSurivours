using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;

/// <summary>
/// 单机角色和武器选择面板。
/// 这里仅负责展示选项、处理点击和保存选择，玩家实体仍由 GameScene 的 ECS 生成系统创建。
/// </summary>
public sealed class CharacterAndWeaponSelectPanel : MonoBehaviour
{
    [Header("可选角色")]
    public List<PlayerAuthoring> allPlayers = new List<PlayerAuthoring>();
    [Header("可选武器卡")]
    public List<UpgradeCardDefinition> allWeaponCards = new List<UpgradeCardDefinition>();
    [Header("选项预制体")]
    [SerializeField] private CharacterSelectSlot characterSlotPrefab;
    [SerializeField] private WeaponSelectSlot weaponSlotPrefab;

    private readonly List<CharacterSelectSlot> characterSlots = new List<CharacterSelectSlot>();
    private readonly List<WeaponSelectSlot> weaponSlots = new List<WeaponSelectSlot>();
    // Slot 可能因 Inspector 中的空引用而跳过创建。单独保存它们在原始列表中的下标，
    // 才能保证 UI 点击始终对应正确的 PlayerAuthoring / WeaponCard。
    private readonly List<int> characterSourceIndices = new List<int>();
    private readonly List<int> weaponSourceIndices = new List<int>();
    private Transform characterContainer;
    private Transform weaponContainer;
    private Button startButton;
    private Button readyButton;
    private int selectedCharacter;
    private int selectedWeapon;
    private bool isMultiplayer;
    // 角色配置使用一次 RPC 再跟一次准备/开始操作。网络往返期间锁住按钮，
    // 防止连续点击把相同选择并发提交两次，导致 UI 与服务端状态难以判断。
    private bool isSubmitting;

    private void Awake()
    {
        characterContainer = transform.Find("CharacterSelectArea/CharacterSelectContainer");
        weaponContainer = transform.Find("WeaponSelectArea/WeaponSelectContainer");
        startButton = transform.Find("BtnStart")?.GetComponent<Button>();
        readyButton = transform.Find("BtnReady")?.GetComponent<Button>();
        startButton?.onClick.AddListener(OnStartClicked);
        readyButton?.onClick.AddListener(OnReadyClicked);
    }

    private void OnEnable()
    {
        isSubmitting = false;
        isMultiplayer = FantasyNetworkManager.Instance != null && FantasyNetworkManager.Instance.RoomState == 1;
        if (!isMultiplayer) SinglePlayerSelectionState.Reset();
        BuildOptions();
        RefreshActionButtons();
    }

    private void OnDestroy()
    {
        startButton?.onClick.RemoveListener(OnStartClicked);
        readyButton?.onClick.RemoveListener(OnReadyClicked);
    }

    /// <summary>按照面板列表动态创建所有角色和武器选项。</summary>
    private void BuildOptions()
    {
        ClearSlots();
        selectedCharacter = 0;
        selectedWeapon = 0;

        for (var i = 0; i < allPlayers.Count; i++)
        {
            if (allPlayers[i] == null || characterSlotPrefab == null || characterContainer == null) continue;
            var slot = Instantiate(characterSlotPrefab, characterContainer, false);
            var index = i;
            slot.Setup(allPlayers[i], _ => SelectCharacter(index));
            characterSlots.Add(slot);
            characterSourceIndices.Add(i);
        }

        for (var i = 0; i < allWeaponCards.Count; i++)
        {
            var card = allWeaponCards[i];
            if (card == null || card.WeaponDefinition == null || weaponSlotPrefab == null || weaponContainer == null) continue;
            var slot = Instantiate(weaponSlotPrefab, weaponContainer, false);
            var index = i;
            slot.Setup(card, _ => SelectWeapon(index));
            weaponSlots.Add(slot);
            weaponSourceIndices.Add(i);
        }

        if (characterSourceIndices.Count > 0) SelectCharacter(characterSourceIndices[0]);
        if (weaponSourceIndices.Count > 0) SelectWeapon(weaponSourceIndices[0]);
    }

    /// <summary>切换角色选项并刷新选中框。</summary>
    private void SelectCharacter(int index)
    {
        if (index < 0 || index >= allPlayers.Count || allPlayers[index] == null) return;
        selectedCharacter = index;
        for (var i = 0; i < characterSlots.Count; i++)
            characterSlots[i].SetSelected(characterSourceIndices[i] == index);
    }

    /// <summary>切换武器选项并刷新选中框。</summary>
    private void SelectWeapon(int index)
    {
        if (index < 0 || index >= allWeaponCards.Count ||
            allWeaponCards[index] == null || allWeaponCards[index].WeaponDefinition == null) return;
        selectedWeapon = index;
        for (var i = 0; i < weaponSlots.Count; i++)
            weaponSlots[i].SetSelected(weaponSourceIndices[i] == index);
    }

    /// <summary>单机点击开始，保存选择并进入正式游戏场景。</summary>
    private void OnStartClicked()
    {
        if (isSubmitting) return;
        if (selectedCharacter >= allPlayers.Count || selectedWeapon >= allWeaponCards.Count) return;
        if (isMultiplayer)
        {
            SubmitLoadoutAndStart().Coroutine();
            return;
        }
        var card = allWeaponCards[selectedWeapon];
        SinglePlayerSelectionState.Save(selectedCharacter, card?.WeaponDefinition?.WeaponId);
        UIManager.Instance?.HidePanel(UiPanelId.CharacterSelect);
        MyScenenManager.GetOrCreate().LoadGameSceneAsync().Forget();
    }

    /// <summary>普通成员提交选择并确认准备；是否真正开始由房主和服务端决定。</summary>
    private void OnReadyClicked()
    {
        if (isSubmitting) return;
        SubmitLoadoutAndReady().Coroutine();
    }

    /// <summary>
    /// 根据当前阶段和本地房主身份显示正确操作按钮。
    /// 按钮的可点击状态还会反映是否正在等待服务器回应。
    /// </summary>
    private void RefreshActionButtons()
    {
        if (startButton != null)
        {
            startButton.gameObject.SetActive(!isMultiplayer || IsLocalOwner());
            startButton.interactable = !isSubmitting;
        }

        if (readyButton != null)
        {
            readyButton.gameObject.SetActive(isMultiplayer && !IsLocalOwner());
            readyButton.interactable = !isSubmitting;
        }
    }

    private bool IsLocalOwner()
    {
        var manager = FantasyNetworkManager.Instance;
        if (manager == null) return false;
        foreach (var member in manager.RoomMembers)
            if (member.RoomPlayerId == manager.RoomPlayerId) return member.IsOwner;
        return false;
    }

    private bool TryGetLoadout(out string characterId, out string weaponId)
    {
        characterId = selectedCharacter >= 0 && selectedCharacter < allPlayers.Count
            ? allPlayers[selectedCharacter]?.CharacterId : string.Empty;
        weaponId = selectedWeapon >= 0 && selectedWeapon < allWeaponCards.Count
            ? allWeaponCards[selectedWeapon]?.WeaponDefinition?.WeaponId : string.Empty;
        return !string.IsNullOrEmpty(characterId) && !string.IsNullOrEmpty(weaponId);
    }

    private async FTask SubmitLoadoutAndReady()
    {
        if (!TryGetLoadout(out var characterId, out var weaponId) || !TryGetNetworkSession(out var session))
        {
            return;
        }

        isSubmitting = true;
        RefreshActionButtons();
        try
        {
            // 先让服务端确认角色和武器，再发送准备消息。若 RPC 失败，绝不能把旧配置标成准备。
            using var response = await session.C2G_SelectLoadoutRequest(characterId, weaponId);
            if (response.ErrorCode != 0)
            {
                Debug.LogWarning($"提交角色配置失败: ErrorCode={response.ErrorCode}");
                return;
            }

            session.C2G_SetLoadoutReadyMessage(true);
        }
        finally
        {
            isSubmitting = false;
            RefreshActionButtons();
        }
    }

    private async FTask SubmitLoadoutAndStart()
    {
        if (!TryGetLoadout(out var characterId, out var weaponId) || !TryGetNetworkSession(out var session))
        {
            return;
        }

        isSubmitting = true;
        RefreshActionButtons();
        try
        {
            using var response = await session.C2G_SelectLoadoutRequest(characterId, weaponId);
            if (response.ErrorCode != 0)
            {
                Debug.LogWarning($"提交角色配置失败: ErrorCode={response.ErrorCode}");
                return;
            }

            using var startResponse = await session.C2G_StartRoomRequest();
            if (startResponse.ErrorCode != 0)
            {
                // 例如成员还未选择或未准备时，服务器拒绝；房主可以继续修改自己的选择后重试。
                Debug.LogWarning($"开始游戏被服务端拒绝: ErrorCode={startResponse.ErrorCode}");
                return;
            }

            // RPC 成功表示服务端已原子地将房间切到 Playing；房间广播随后也会到达其他成员。
            EnterGameScene();
        }
        finally
        {
            isSubmitting = false;
            RefreshActionButtons();
        }
    }

    /// <summary>
    /// 由房间状态广播调用。普通成员没有“开始”按钮，只能通过这条服务端推送得知可以进入正式对局。
    /// </summary>
    public void ApplyRoomState(int roomState)
    {
        if (isMultiplayer && roomState == 2)
        {
            EnterGameScene();
        }
    }

    /// <summary>隐藏选择 UI 后进入 GameScene；场景管理器内部会忽略同一时刻的重复加载请求。</summary>
    private void EnterGameScene()
    {
        UIManager.Instance?.HidePanel(UiPanelId.CharacterSelect);
        MyScenenManager.GetOrCreate().LoadGameSceneAsync().Forget();
    }

    private bool TryGetNetworkSession(out Session session)
    {
        session = FantasyNetworkManager.Instance?.Session;
        return session != null && !session.IsDisposed;
    }

    private void ClearSlots()
    {
        foreach (var slot in characterSlots) if (slot != null) Destroy(slot.gameObject);
        foreach (var slot in weaponSlots) if (slot != null) Destroy(slot.gameObject);
        characterSlots.Clear();
        weaponSlots.Clear();
        characterSourceIndices.Clear();
        weaponSourceIndices.Clear();
    }
}
