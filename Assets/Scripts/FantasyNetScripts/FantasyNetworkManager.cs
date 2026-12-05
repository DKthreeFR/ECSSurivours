#if FANTASY_UNITY
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using UnityEngine;

/// <summary>
/// Fantasy 客户端网络管理器。
/// 当前仍保留最小 RPC 测试，但管理器本身负责跨场景持有 KCP Session 和房间身份。
/// </summary>
public sealed class FantasyNetworkManager : MonoBehaviour
{
    /// <summary>
    /// 当前客户端唯一的 Fantasy 网络管理器。
    /// 其他模块通过它读取 Session 和房间身份，不需要在场景之间传递网络对象引用。
    /// </summary>
    public static FantasyNetworkManager Instance { get; private set; }

    private readonly Queue<DamageNumberEvent> damageNumbers = new Queue<DamageNumberEvent>();
    private long lastDamageSequence;
    private long minimumDamageTick;
    public int DamageNumbersVersion { get; private set; }

    public bool TryDequeueDamageNumber(out DamageNumberEvent damage) => damageNumbers.TryDequeue(out damage);

    /// <summary>逐条复制并去重；同一帧收到的多个批次必须全部保留。</summary>
    public void AddDamageResults(G2C_WeaponHitResultMessage message)
    {
        if (RoomId == 0 || RoomId != message.RoomId || RoomPlayerId != message.RoomPlayerId ||
            message.ServerTick < minimumDamageTick || RoomState != 2) return;
        foreach (var result in message.Results)
        {
            if (result == null || result.HitSequence <= lastDamageSequence || result.Damage <= 0 ||
                !float.IsFinite(result.PositionX) || !float.IsFinite(result.PositionY) ||
                !float.IsFinite(result.PositionZ)) continue;
            lastDamageSequence = result.HitSequence;
            // 上限只限制表现队列，避免卡顿恢复时积累大量过期数字。
            if (damageNumbers.Count == 512) damageNumbers.Dequeue();
            damageNumbers.Enqueue(new DamageNumberEvent
            {
                Value = result.Damage,
                Position = new Unity.Mathematics.float3(result.PositionX, result.PositionY, result.PositionZ)
            });
        }
    }

    // 关闭 Domain Reload 时，场景对象可能保留，但静态引用会在新一轮 Play Mode 中重新初始化。
    private static bool resetPending;

    /// <summary>
    /// 注册唯一网络管理器并让它跨场景存在。
    /// 重复对象只销毁自身，不能关闭仍由单例使用的 Fantasy Runtime。
    /// </summary>
    private void Awake()
    {
        if (!Register())
        {
            return;
        }

        DontDestroyOnLoad(gameObject);
        friendsRuntimeAdapter = new FantasyFriendsRuntimeAdapter(this);
        FriendsRuntime.SetService(friendsRuntimeAdapter);
        EnsureInput();
    }

    /// <summary>
    /// 确保持久化网络对象拥有独立的本地输入发送器。
    /// 输入发送器必须和网络管理器一起跨场景存在，否则进入 GameScene 后客户端只会本地移动，
    /// 服务端永远收不到 C2G_PlayerInputMessage。
    /// </summary>
    private void EnsureInput()
    {
        if (GetComponent<FantasyNetworkPlayerInputSender>() == null)
        {
            gameObject.AddComponent<FantasyNetworkPlayerInputSender>();
        }

        // 正式武器把命中目标写入 ECS Buffer；发送器负责把这些纯数据转成 Fantasy 消息。
        // 它和输入发送器一样必须跨场景存在，避免切换到 GameScene 后丢失网络适配器。
        if (GetComponent<NetworkEnemyHitSender>() == null)
        {
            gameObject.AddComponent<NetworkEnemyHitSender>();
        }

        // 直线武器生成子弹时会写入开火意图；这个适配器负责把意图发给服务端，
        // 使其他客户端能够看到同一枚远端视觉子弹。
        if (GetComponent<NetworkWeaponFireSender>() == null)
        {
            gameObject.AddComponent<NetworkWeaponFireSender>();
        }

        if (GetComponent<NetworkLootPickupSender>() == null)
        {
            gameObject.AddComponent<NetworkLootPickupSender>();
        }
    }

    /// <summary>
    /// 将当前对象登记为单例；该方法也会被 AfterSceneLoad 调用，以兼容关闭 Scene Reload 的情况。
    /// </summary>
    private bool Register()
    {
        if (Instance == null)
        {
            Instance = this;
            return true;
        }

        if (Instance == this)
        {
            return true;
        }

        Destroy(gameObject);
        return false;
    }

    [Header("服务器地址")]
    [SerializeField] private string remoteIP = "127.0.0.1";
    [SerializeField] private int remotePort = 20000;
    [SerializeField] private FantasyRuntime.NetworkProtocolType protocol = FantasyRuntime.NetworkProtocolType.KCP;

    [Header("连接设置")]
    [SerializeField] private bool connectOnStart = true;
    [SerializeField] private int connectTimeout = 5000;
    [SerializeField] private bool enableReceiveMessageJsonLog;

    [Header("心跳设置")]
    [SerializeField] private bool enableHeartbeat = true;
    [SerializeField] private int heartbeatInterval = 2000;
    [SerializeField] private int heartbeatTimeOut = 30000;
    [SerializeField] private int heartbeatTimeOutInterval = 5000;
    [SerializeField] private int maxPingSamples = 4;

    [Header("RPC 测试")]
    [SerializeField] private string testTag = "Unity RPC test";

    private Session session;
    private FantasyFriendsRuntimeAdapter friendsRuntimeAdapter;
    private bool isConnecting;
    private bool testSent;
    private readonly List<NetworkRoomMemberSnapshot> members = new();
    private readonly List<NetworkPlayerPositionSnapshot> positions = new();
    private readonly List<NetworkEnemySnapshot> enemies = new();
    private readonly List<long> killedEnemyIds = new();
    private readonly List<NetworkEnemyProjectileSnapshot> enemyProjectiles = new();
    private readonly List<NetworkLootSnapshot> loot = new();
    private readonly List<NetworkLootPickedSnapshot> lootPicked = new();
    private readonly List<NetworkWeaponFireSnapshot> weaponFires = new();
    // 好友模块的本地缓存：网络消息到达后复制为纯数据，UI 只读取这些集合。
    private readonly List<NetworkFriendSnapshot> friends = new();
    private readonly List<NetworkFriendRequestSnapshot> friendRequests = new();
    private readonly List<NetworkChatSnapshot> chats = new();
    private NetworkWaveSnapshot wave;
    private NetworkUpgradeSnapshot upgrade;
    private NetworkShopSnapshot shop;
    private readonly NetworkLocalInputHistory inputHistory = new();
    public bool IsSettlementInputLocked { get; private set; }

    private void BeginSettlementInputLock()
    {
        if (IsSettlementInputLocked) return;
        IsSettlementInputLocked = true;
        inputHistory.DiscardPendingInputs();
    }
    private float nextPositionLogTime;
    private float nextPredictionLogTime;
    private float nextEnemyLogTime;

    /// <summary>
    /// 只有收到连接成功回调后才会返回 true。
    /// 这和“已经创建了 Session 对象”是两个不同阶段。
    /// </summary>
    public bool IsConnected { get; private set; }

    /// <summary>
    /// 连接请求已发起但尚未收到成功回调时为 true。
    /// ECS Bridge 只读取此值，不保存或操作 Session。
    /// </summary>
    public bool IsConnecting => isConnecting;

    public int RemotePort => remotePort;

    public Session Session => session;

    /// <summary>
    /// 判断消息携带的 Session 是否仍是当前 Play Mode 使用的连接。
    /// 关闭并重新进入 Play Mode 时，旧连接的回调或排队消息可能比新连接晚到；
    /// 这些消息不能再修改新连接的房间状态。
    /// </summary>
    /// <param name="candidate">消息处理器收到消息时携带的 Session。</param>
    /// <returns>Session 仍属于当前连接时返回 true。</returns>
    public bool IsCurrentSession(Session candidate)
    {
        return candidate != null && !candidate.IsDisposed &&
               session != null && !session.IsDisposed &&
               candidate.Id == session.Id;
    }

    /// <summary>
    /// 判断房间广播是否属于当前连接已经确认加入的房间。
    /// RoomId 和 RoomPlayerId 都必须匹配，避免旧房间状态在重连时污染客户端。
    /// </summary>
    /// <param name="roomId">广播中的服务端 RoomId。</param>
    /// <param name="players">广播中的房间成员快照。</param>
    /// <returns>广播确认属于当前房间和当前成员时返回 true。</returns>
    public bool IsCurrentRoom(long roomId, IReadOnlyList<RoomPlayerState> players)
    {
        if (RoomId == 0 || RoomPlayerId == 0 || RoomId != roomId || players == null)
        {
            return false;
        }

        foreach (var player in players)
        {
            if (player != null && player.RoomPlayerId == RoomPlayerId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 服务端确认的当前房间 ID，在场景切换时由持久化网络管理器保留。
    /// </summary>
    public long RoomId { get; private set; }

    /// <summary>
    /// 服务端为当前连接分配的临时房间成员 ID，在场景切换时由持久化网络管理器保留。
    /// </summary>
    public long RoomPlayerId { get; private set; }
    public string RoomName { get; private set; } = string.Empty;
    public int MaxPlayerCount { get; private set; }

    /// <summary>登录后由服务端确认的全局账号 ID。</summary>
    public long AccountId { get; private set; }

    /// <summary>登录后由服务端确认的显示名称。</summary>
    public string UserName { get; private set; } = string.Empty;

    public bool IsLoggedIn => AccountId > 0;

    private bool accountReplacementHandling;

    /// <summary>
    /// 顶号时清理旧连接的房间和运行时玩家，并返回主界面。
    /// 断线回调会再次清理状态，但不会重复执行场景跳转。
    /// </summary>
    public void HandleAccountReplaced(string reason)
    {
        if (accountReplacementHandling)
        {
            return;
        }

        accountReplacementHandling = true;
        HandleAccountReplacedAsync(reason).Forget();
    }

    private async UniTaskVoid HandleAccountReplacedAsync(string reason)
    {
        try
        {
            PlayerSpawnSystem.BeginRuntimeCleanup();
            ResetRoom();
            ClearAccountIdentity();

            // 顶号发生在游戏、房间或大厅时都统一关闭旧界面。
            UIManager.Instance?.HidePanel(UiPanelId.Lobby);
            UIManager.Instance?.HidePanel(UiPanelId.Room);
            UIManager.Instance?.HidePanel(UiPanelId.CharacterSelect);
            UIManager.Instance?.HidePanel(UiPanelId.Login);
            UIManager.Instance?.HidePanel(UiPanelId.Register);

            var oldSession = session;
            if (oldSession != null && !oldSession.IsDisposed)
            {
                oldSession.Dispose();
            }

            await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate);
            PlayerSpawnSystem.DestroyRuntimePlayers();
            await MyScenenManager.GetOrCreate().LoadMainSceneAsync();
            // 主场景加载完成后再显示提示，避免被 OnSceneLoaded 的面板清理隐藏。
            UIManager.Instance?.ShowPanel(UiPanelId.MainMenu);
            TipPanel.Show(string.IsNullOrWhiteSpace(reason) ? "账号已在其他连接登录。" : reason);
        }
        finally
        {
            accountReplacementHandling = false;
        }
    }

    /// <summary>
    /// 最近一次收到的服务端房间阶段。
    /// </summary>
    public int RoomState { get; private set; }

    /// <summary>
    /// 当前房间成员的客户端纯数据快照，供场景切换后生成本地/远端 ECS 玩家使用。
    /// 集合中的数据来自服务端广播，不保存对象池消息本身。
    /// </summary>
    public IReadOnlyList<NetworkRoomMemberSnapshot> RoomMembers => members;
    // 成员快照和重置都有独立版本，Bridge 无需每帧重新转换名单和武器。
    public long MembersVersion { get; private set; }

    /// <summary>
    /// 最近一次收到的服务端玩家位置快照，供 Movement 模块和 ECS Bridge 读取。
    /// 集合中的数据是客户端复制的纯值，不是 Fantasy 对象池消息。
    /// </summary>
    public IReadOnlyList<NetworkPlayerPositionSnapshot> PlayerPositions => positions;

    /// <summary>
    /// 最近一次服务端敌人快照，供 FantasyNetworkEcsBridge 复制到 ECS。
    /// </summary>
    public IReadOnlyList<NetworkEnemySnapshot> Enemies => enemies;
    public IReadOnlyList<long> KilledEnemyIds => killedEnemyIds;

    /// <summary>最近一次服务端敌人投射物快照，供 Enemy 模块显示远端子弹。</summary>
    public IReadOnlyList<NetworkEnemyProjectileSnapshot> EnemyProjectiles => enemyProjectiles;

    /// <summary>最近一次服务端掉落物完整快照。</summary>
    public IReadOnlyList<NetworkLootSnapshot> Loot => loot;

    /// <summary>
    /// 网络层收到的、尚未复制到 ECS 的远端开火事件。
    /// 事件是一次性的，不像位置快照那样只保留“最后一份”。
    /// </summary>
    public IReadOnlyList<NetworkWeaponFireSnapshot> WeaponFires => weaponFires;
    public IReadOnlyList<NetworkFriendSnapshot> Friends => friends;
    public IReadOnlyList<NetworkFriendRequestSnapshot> FriendRequests => friendRequests;
    public IReadOnlyList<NetworkChatSnapshot> Chats => chats;
    // 数据更新事件，避免网络回调直接操作 Unity UI 层级。
    public event Action FriendsChanged;
    public event Action ChatReceived;

    /// <summary>最近一次服务端 Wave 快照，供 ECS Bridge 和联机 HUD 读取。</summary>
    public NetworkWaveSnapshot Wave => wave;

    /// <summary>最近一次服务端属性结算快照，供升级面板读取。</summary>
    public NetworkUpgradeSnapshot Upgrade => upgrade;

    /// <summary>最近一次服务端商店快照，供商店面板读取。</summary>
    public NetworkShopSnapshot Shop => shop;

    /// <summary>取得仍可发送协议的当前连接，避免大厅和房间请求各自重复检查 Session。</summary>
    private bool TryGetActiveSession(out Session activeSession)
    {
        activeSession = session;
        return IsConnected && activeSession != null && !activeSession.IsDisposed;
    }

    /// <summary>请求服务端创建房间；成功后立即保存服务端分配的房间身份。</summary>
    public async FTask<G2C_CreateRoomResponse> CreateRoom(string roomName, int maxPlayerCount)
    {
        if (!TryGetActiveSession(out var activeSession) || string.IsNullOrWhiteSpace(roomName)) return null;
        var response = await activeSession.C2G_CreateRoomRequest(roomName, maxPlayerCount);
        if (response != null && response.ErrorCode == 0)
        {
            SetIdentity(response.RoomId, response.RoomPlayerId);
            SetRoomMetadata(response.RoomName, response.MaxPlayerCount);
        }
        return response;
    }

    /// <summary>请求加入服务端房间；成功后只接受服务端返回的成员身份。</summary>
    public async FTask<G2C_JoinRoomResponse> JoinRoom(long roomId)
    {
        if (!TryGetActiveSession(out var activeSession) || roomId <= 0) return null;
        var response = await activeSession.C2G_JoinRoomRequest(roomId);
        if (response != null && response.ErrorCode == 0)
        {
            SetIdentity(response.RoomId, response.RoomPlayerId);
            SetRoomMetadata(response.RoomName, response.MaxPlayerCount);
        }
        return response;
    }

    /// <summary>请求当前 Gate Scene 的等待房间列表。</summary>
    public async FTask<G2C_QueryRoomListResponse> QueryRoomList()
    {
        return TryGetActiveSession(out var activeSession)
            ? await activeSession.C2G_QueryRoomListRequest()
            : null;
    }

    /// <summary>向服务端提交账号注册请求。</summary>
    public async FTask<G2C_RegisterResponse> RegisterAccount(string userName, string accountName, string password)
    {
        if (!TryGetActiveSession(out var activeSession)) return null;
        return await activeSession.C2G_RegisterRequest(userName, accountName, password);
    }

    /// <summary>向服务端提交账号登录请求，成功后保存账号身份供后续界面和房间使用。</summary>
    public async FTask<G2C_LoginResponse> LoginAccount(string accountName, string password)
    {
        if (!TryGetActiveSession(out var activeSession)) return null;
        var response = await activeSession.C2G_LoginRequest(accountName, password);
        if (response != null && response.ErrorCode == 0)
        {
            SetAccountIdentity(response.AccountId, response.UserName);
        }
        return response;
    }

    public void SetAccountIdentity(long accountId, string userName)
    {
        // 切换账号时不能沿用上一个账号的好友和聊天缓存。
        if (AccountId != 0 && AccountId != accountId)
        {
            ClearSocialCache();
        }

        AccountId = accountId;
        UserName = userName ?? string.Empty;
    }

    public void ClearAccountIdentity()
    {
        AccountId = 0;
        UserName = string.Empty;
        ClearSocialCache();
    }

    /// <summary>清理只属于当前登录账号的好友和聊天内存缓存。</summary>
    private void ClearSocialCache()
    {
        var hadSocialData = friends.Count > 0 || friendRequests.Count > 0 || chats.Count > 0;
        friends.Clear();
        friendRequests.Clear();
        chats.Clear();

        if (hadSocialData)
        {
            FriendsChanged?.Invoke();
            ChatReceived?.Invoke();
        }
    }

    /// <summary>向服务端设置当前成员的大厅准备状态。</summary>
    public bool SetRoomReady(bool isReady)
    {
        if (!TryGetActiveSession(out var activeSession)) return false;
        activeSession.C2G_ReadyMessage(isReady);
        return true;
    }

    /// <summary>请求房主推进房间到角色选择或正式游戏阶段。</summary>
    public async FTask<G2C_StartRoomResponse> StartRoom()
    {
        return TryGetActiveSession(out var activeSession)
            ? await activeSession.C2G_StartRoomRequest()
            : null;
    }

    /// <summary>向服务端提交购买商店卡请求。</summary>
    public async FTask<G2C_PurchaseShopCardResponse> PurchaseShopCard(string cardId)
    {
        if (session == null || session.IsDisposed || string.IsNullOrEmpty(cardId))
        {
            return null;
        }

        return await session.C2G_PurchaseShopCardRequest(cardId);
    }

    /// <summary>向服务端提交刷新属性卡请求。</summary>
    public async FTask<G2C_RefreshUpgradeResponse> RefreshUpgradeCards()
    {
        if (session == null || session.IsDisposed)
        {
            return null;
        }

        return await session.C2G_RefreshUpgradeRequest();
    }

    /// <summary>向服务端提交刷新商店卡请求。</summary>
    public async FTask<G2C_RefreshShopResponse> RefreshShopCards()
    {
        if (session == null || session.IsDisposed)
        {
            return null;
        }

        return await session.C2G_RefreshShopRequest();
    }

    /// <summary>向服务端提交切换商店卡锁定状态的请求。</summary>
    public async FTask<G2C_ToggleShopLockResponse> ToggleShopLock(int index)
    {
        if (session == null || session.IsDisposed)
        {
            return null;
        }

        return await session.C2G_ToggleShopLockRequest(index);
    }

    /// <summary>向服务端提交当前成员已完成商店操作。</summary>
    public void ContinueShop()
    {
        if (session == null || session.IsDisposed)
        {
            return;
        }

        session.C2G_ContinueShopMessage();
    }

    /// <summary>向服务端提交当前客户端点击的稳定属性卡 ID。</summary>
    public async FTask<G2C_SelectUpgradeCardResponse> SelectUpgradeCard(string cardId)
    {
        if (session == null || session.IsDisposed || string.IsNullOrEmpty(cardId))
        {
            return null;
        }

        return await session.C2G_SelectUpgradeCardRequest(cardId);
    }

    /// <summary>向服务端请求离开当前房间，并在成功后清理本地房间身份。</summary>
    public async FTask<G2C_LeaveRoomResponse> LeaveRoom()
    {
        if (!TryGetActiveSession(out var activeSession)) return null;
        var response = await activeSession.C2G_LeaveRoomRequest();
        if (response != null && response.ErrorCode == 0) ResetRoom();
        return response;
    }

    public async FTask<G2C_FriendsSnapshotResponse> QueryFriends()
    {
        // 请求当前账号的好友和申请列表；返回值由调用方负责释放对象池消息。
        return TryGetActiveSession(out var active)
            ? await active.C2G_QueryFriendsRequest()
            : null;
    }

    public async FTask<G2C_AddFriendResponse> AddFriend(long id)
    {
        // 向服务端发送添加好友意图，服务端负责账号存在性和重复关系校验。
        return TryGetActiveSession(out var session)
            ? await session.C2G_AddFriendRequest(id)
            : null;
    }

    public async FTask<G2C_DeleteFriendResponse> DeleteFriend(long id)
    {
        return TryGetActiveSession(out var session)
            ? await session.C2G_DeleteFriendRequest(id)
            : null;
    }

    public async FTask<G2C_RespondFriendResponse> RespondFriend(long id, bool accept)
    {
        return TryGetActiveSession(out var session)
            ? await session.C2G_RespondFriendRequest(id, accept)
            : null;
    }

    public async FTask<G2C_SendChatResponse> SendChat(long id, string content)
    {
        return TryGetActiveSession(out var session)
            ? await session.C2G_SendChatRequest(id, content)
            : null;
    }

    public async FTask<G2C_InviteFriendRoomResponse> InviteFriend(long id)
    {
        return TryGetActiveSession(out var session)
            ? await session.C2G_InviteFriendRoomRequest(id)
            : null;
    }
    public void SetFriends(G2C_FriendsSnapshotResponse message)
    {
        SetFriendsCore(message?.Friends, message?.Requests);
    }

    /// <summary>处理服务端主动推送的好友快照（IMessage）。</summary>
    public void SetFriends(G2C_FriendsSnapshotMessage message)
    {
        SetFriendsCore(message?.Friends, message?.Requests);
    }

    private void SetFriendsCore(
        IReadOnlyList<FriendState> friendStates,
        IReadOnlyList<FriendRequestState> requestStates)
    {
        // 将对象池消息复制为独立数据，然后通知 FriendsPanel 重建列表。
        friends.Clear();
        friendRequests.Clear();
        if (friendStates != null)
        {
            foreach (var f in friendStates)
                if (f != null)
                    friends.Add(new NetworkFriendSnapshot(f.AccountId, f.UserName, f.AvatarId, f.IsOnline));
        }
        if (requestStates != null)
        {
            foreach (var r in requestStates)
                if (r != null)
                    friendRequests.Add(new NetworkFriendRequestSnapshot(r.AccountId, r.UserName, r.AvatarId));
        }
        Debug.Log($"[FantasyNetwork] 好友缓存已更新: Friends={friends.Count}, Requests={friendRequests.Count}");
        FriendsChanged?.Invoke();
    }
    public void AddChat(G2C_ChatMessage message)
    {
        // 保存一条聊天记录并通知当前 ChatPanel 生成新的气泡。
        if (message == null) return;
        chats.Add(new NetworkChatSnapshot(
            message.FromAccountId,
            message.FromUserName,
            message.ToAccountId,
            message.Content,
            message.SentAtUnixMs));
        ChatReceived?.Invoke();
    }

    /// <summary>清除当前房间快照，供主动离开和连接断开共用。</summary>
    public void ClearRoomIdentity() => ResetRoom();

    /// <summary>
    /// 将待处理开火事件复制给 ECS Bridge，并从网络管理器队列中移除。
    /// </summary>
    public void CopyWeaponFires(List<NetworkWeaponFireSnapshot> target)
    {
        if (target == null)
        {
            return;
        }

        target.Clear();
        target.AddRange(weaponFires);
        weaponFires.Clear();
    }

    /// <summary>
    /// 保存一个经过当前连接校验的服务端开火事件，等待主线程 Bridge 复制到 ECS。
    /// </summary>
    public void AddWeaponFire(G2C_WeaponFireMessage message)
    {
        if (message == null ||
            message.RoomId != RoomId ||
            message.RoomPlayerId == 0 ||
            string.IsNullOrEmpty(message.WeaponId))
        {
            return;
        }

        weaponFires.Add(new NetworkWeaponFireSnapshot(
            message.RoomPlayerId,
            message.WeaponId,
            message.PositionX,
            message.PositionY,
            message.PositionZ,
            message.DirectionX,
            message.DirectionZ));
    }

    /// <summary>最近一次敌人快照对应的服务端 Enemy Tick。</summary>
    public long EnemyServerTick { get; private set; }

    /// <summary>最近一次服务端掉落物快照的固定 Tick。</summary>
    public long LootServerTick { get; private set; }

    /// <summary>保存服务端确认的掉落拾取事件，等待 ECS Bridge 在主线程消费。</summary>
    public void AddLootPicked(G2C_LootPickedMessage message)
    {
        if (message == null || message.RoomId != RoomId || message.DropId == 0 ||
            message.RoomPlayerId == 0)
        {
            return;
        }

        lootPicked.Add(new NetworkLootPickedSnapshot(
            message.RoomId, message.DropId, message.RoomPlayerId));
    }

    /// <summary>复制并清空待处理的掉落拾取事件。</summary>
    public void CopyLootPicked(List<NetworkLootPickedSnapshot> target)
    {
        if (target == null)
        {
            return;
        }

        target.Clear();
        target.AddRange(lootPicked);
        lootPicked.Clear();
    }

    /// <summary>
    /// 最近一份位置快照对应的服务端模拟 Tick。
    /// </summary>
    public long ServerTick { get; private set; }

    /// <summary>服务端最近确认到的本地输入序号；尚未确认时为 -1。</summary>
    public long ConfirmedInputTick => inputHistory.LastConfirmedInputTick;

    /// <summary>
    /// 将尚未被服务端确认的输入复制给 ECS Bridge，供本地回滚系统重放。
    /// 网络管理器仍然是输入历史的所有者，ECS 只读取这一帧的纯值副本。
    /// </summary>
    /// <param name="target">接收输入副本的列表。</param>
    public void CopyPendingInputs(List<NetworkLocalInputSample> target)
    {
        if (target == null)
        {
            return;
        }

        inputHistory.CopyPendingInputs(target);
    }

    /// <summary>
    /// 保存服务端在创建或加入房间时确认的身份快照。
    /// </summary>
    /// <param name="roomId">服务端确认的房间 ID。</param>
    /// <param name="roomPlayerId">服务端分配给当前连接的临时房间成员 ID。</param>
    public void SetIdentity(long roomId, long roomPlayerId)
    {
        if (RoomId != roomId || RoomPlayerId != roomPlayerId)
        {
            ResetRoom();
        }

        RoomId = roomId;
        RoomPlayerId = roomPlayerId;
    }

    public void SetRoomMetadata(string roomName, int maxPlayerCount)
    { RoomName = roomName ?? string.Empty; MaxPlayerCount = maxPlayerCount; }

    /// <summary>
    /// 记录刚刚发送给服务端的本地输入。
    /// 发送器和预测系统共享这个入口，保证未来重放的数据与实际发出的协议字段一致。
    /// </summary>
    /// <param name="inputTick">客户端输入序号。</param>
    /// <param name="moveX">移动 X 分量。</param>
    /// <param name="moveZ">移动 Z 分量。</param>
    public void RecordInput(long inputTick, float moveX, float moveZ)
    {
      //如果输入目前被锁定（比如结算阶段 ），则不记录输入
        if (IsSettlementInputLocked) moveX = moveZ = 0f;
        //记录输入历史
        inputHistory.TryRecord(inputTick, moveX, moveZ);
    }

    /// <summary>
    /// 复制服务端广播的成员列表，避免跨场景保存 Fantasy 对象池消息或网络对象引用。
    /// </summary>
    /// <param name="players">当前房间成员的服务端公开状态。</param>
    public void SetMembers(IReadOnlyList<RoomPlayerState> players)
    {
        members.Clear();
        MembersVersion++;

        if (players == null)
        {
            return;
        }

        foreach (var player in players)
        {
            if (player == null)
            {
                continue;
            }

            var weapons = new List<NetworkWeaponRuntimeSnapshot>();
            if (player.Weapons != null)
            {
                foreach (var weapon in player.Weapons)
                {
                    if (weapon == null || string.IsNullOrEmpty(weapon.WeaponId)) continue;
                    weapons.Add(new NetworkWeaponRuntimeSnapshot(
                        weapon.WeaponId, weapon.Level, weapon.AttackDamage, weapon.Cooldown,
                        weapon.DetectionSize, weapon.BulletMoveSpeed, weapon.RotationSpeed,
                        weapon.OrbitDistance, weapon.OrbitCount, weapon.AttackRange));
                }
            }

            members.Add(new NetworkRoomMemberSnapshot(
                player.RoomPlayerId,
                player.IsReady,
                player.IsOwner,
                player.CharacterId,
                player.WeaponId,
                player.IsLoadoutReady,
                player.IsRestartReady,
                weapons,
                player.UserName));
        }
    }

    /// <summary>
    /// 保存最近一次收到的服务端房间阶段，供场景和 ECS 桥接读取。
    /// </summary>
    /// <param name="roomState">协议中的房间阶段值。</param>
    public void SetState(int roomState)
    {
        RoomState = roomState;
    }

    /// <summary>
    /// 清空只属于当前房间的网络快照和预测缓存。
    /// 创建/加入新房间、断线或连接失败时都必须执行，避免上一局的位置和输入进入下一局。
    /// </summary>
    private void ResetRoom()
    {
        IsSettlementInputLocked = false;
        damageNumbers.Clear();
        lastDamageSequence = 0;
        minimumDamageTick = 0;
        DamageNumbersVersion++;
        RoomId = 0;
        RoomPlayerId = 0;
        RoomName = string.Empty;
        MaxPlayerCount = 0;
        RoomState = 0;
        ServerTick = 0;
        EnemyServerTick = 0;
        LootServerTick = 0;
        members.Clear();
        MembersVersion++;
        positions.Clear();
        enemies.Clear();
        killedEnemyIds.Clear();
        enemyProjectiles.Clear();
        loot.Clear();
        lootPicked.Clear();
        weaponFires.Clear();
        wave = null;
        upgrade = null;
        shop = null;
        inputHistory.Reset();
        nextPositionLogTime = 0f;
        nextPredictionLogTime = 0f;
        nextEnemyLogTime = 0f;
    }

    /// <summary>
    /// 复制服务端位置快照，加入到NetWoorkManager中的currentPlayerPositions，相当于更新所有玩家位置，并丢弃可能晚到的旧服务端 Tick。
    /// </summary>
    /// <param name="players">消息中的服务端玩家位置。</param>
    /// <param name="serverTick">生成消息时的服务端模拟 Tick。</param>
    public void SetPositions(IReadOnlyList<PlayerPositionState> players, long serverTick)
    {
        if (serverTick < ServerTick)
        {
            return;
        }

        positions.Clear();
        ServerTick = serverTick;

        if (players != null)
        {
            foreach (var player in players)
            {
                if (player == null || player.RoomPlayerId == 0)
                {
                    continue;
                }

                positions.Add(new NetworkPlayerPositionSnapshot(
                    player.RoomPlayerId,
                    player.PositionX,
                    player.PositionY,
                    player.PositionZ,
                    player.LastProcessedInputTick,
                    player.MaxHp,
                    player.CurrentHp,
                    player.IsDead,
                    player.RespawnTicksRemaining,
                    player.Gold,
                    player.Experience,
                    player.PendingUpgradeSelections,
                    player.Level,
                    player.NextLevelExperience,
                    player.PickupRange,
                    player.PickupSpeed,
                    player.MoveSpeed));
            }
        }

        ObserveLocalInputConfirmation(serverTick);

        // 服务端默认 30 Hz；日志只每秒输出一次，避免控制台被每个 Tick 刷满。
        if (Time.unscaledTime < nextPositionLogTime)
        {
            return;
        }

        nextPositionLogTime = Time.unscaledTime + 1f;
        var summary = string.Empty;
        foreach (var player in positions)
        {
            summary +=
                $"[RoomPlayerId={player.RoomPlayerId}, " +
                $"Position=({player.PositionX:F2},{player.PositionY:F2},{player.PositionZ:F2}), " +
                $"ProcessedInputTick={player.LastProcessedInputTick}, " +
                $"Hp={player.CurrentHp}/{player.MaxHp}, Dead={player.IsDead}] ";
        }

        Debug.Log(
            $"[FantasyNetMovement] 收到服务端位置快照: ServerTick={ServerTick}, " +
            $"Players={positions.Count}, {summary}");
    }

    /// <summary>
    /// 复制服务端敌人快照。
    /// 快照是“当前仍存在的全部敌人”；击杀 ID 额外告诉表现层哪些移除应播放死亡效果。
    /// </summary>
    public void SetEnemies(IReadOnlyList<EnemyState> states,
        IReadOnlyList<EnemyProjectileState> projectileStates,
        IReadOnlyList<long> killedIds, long serverTick)
    {
      // 忽略旧服务端 Tick 的敌人快照，避免重复处理。
        if (serverTick < EnemyServerTick)
        {
            return;
        }

        enemies.Clear();
        killedEnemyIds.Clear();
        enemyProjectiles.Clear();
        EnemyServerTick = serverTick;

        if (killedIds != null)
        {
            foreach (var enemyId in killedIds)
            {
                if (enemyId != 0)
                {
                    killedEnemyIds.Add(enemyId);
                }
            }
        }

        if (states != null)
        {
            foreach (var state in states)
            {
                if (state == null || state.EnemyId == 0)
                {
                    continue;
                }

                enemies.Add(new NetworkEnemySnapshot(
                    state.EnemyId,
                    state.EnemyType,
                    state.PositionX,
                    state.PositionY,
                    state.PositionZ,
                    state.RotationY,
                    state.MaxHp,
                    state.CurrentHp,
                    CopyPath(state.Path)));
            }
        }

        if (projectileStates != null)
        {
            foreach (var state in projectileStates)
            {
                if (state == null || state.ProjectileId == 0)
                {
                    continue;
                }

                enemyProjectiles.Add(new NetworkEnemyProjectileSnapshot(
                    state.ProjectileId,
                    state.SourceEnemyId,
                    state.PositionX,
                    state.PositionY,
                    state.PositionZ,
                    state.VelocityX,
                    state.VelocityZ));
            }
        }

        if (Time.unscaledTime < nextEnemyLogTime)
        {
            return;
        }

        nextEnemyLogTime = Time.unscaledTime + 1f;
        var summary = string.Empty;
        foreach (var enemy in enemies)
        {
            summary += $"[EnemyId={enemy.EnemyId}, Hp={enemy.CurrentHp}/{enemy.MaxHp}] ";
        }

        Debug.Log(
            $"[FantasyNetEnemy] 收到服务端敌人快照: ServerTick={EnemyServerTick}, " +
            $"Enemies={enemies.Count}, Projectiles={enemyProjectiles.Count}, {summary}");
    }

    private static IReadOnlyList<NetworkEnemyPathNodeSnapshot> CopyPath(
        IReadOnlyList<EnemyPathNode> nodes)
    {
        if (nodes == null || nodes.Count == 0)
        {
            return Array.Empty<NetworkEnemyPathNodeSnapshot>();
        }

        var path = new List<NetworkEnemyPathNodeSnapshot>(nodes.Count);
        foreach (var node in nodes)
        {
            if (node != null)
            {
                path.Add(new NetworkEnemyPathNodeSnapshot(node.PositionX, node.PositionY, node.PositionZ));
            }
        }

        return path;
    }

    /// <summary>复制服务端掉落物快照，忽略旧 Tick。</summary>
    public void SetLoot(G2C_LootSnapshotMessage message)
    {
        if (message == null || message.RoomId != RoomId || message.ServerTick < LootServerTick)
        {
            return;
        }

        loot.Clear();
        LootServerTick = message.ServerTick;
        foreach (var drop in message.Drops)
        {
            if (drop == null || drop.DropId == 0)
            {
                continue;
            }

            loot.Add(new NetworkLootSnapshot(drop.DropId, drop.DropType,
                drop.PositionX, drop.PositionY, drop.PositionZ, drop.Value,
                drop.AttractedRoomPlayerId));
        }
    }

    /// <summary>
    /// 从对象池协议消息复制服务端 Wave 结果。
    /// ServerTick 单调递增，同一房间迟到的旧状态不能覆盖已经显示的较新结果。
    /// </summary>
    public void SetWaveState(G2C_WaveStateMessage state)
    {
        if (state == null || state.RoomId != RoomId ||
            (wave != null && state.ServerTick < wave.ServerTick))
        {
            return;
        }

        if (wave != null && wave.WaveState != 0 && state.WaveState == 0)
        {
            damageNumbers.Clear();
            minimumDamageTick = state.ServerTick;
            DamageNumbersVersion++;
        }

        // 关闭升级面板不能解锁：后面还要进入商店、等待其他成员继续。
        // 只在服务端确认新一波或新一局开始时解除输入限制。
        if (IsSettlementInputLocked && state.WaveState == 0 && !state.IsWaveEnded &&
            (wave == null || wave.WaveState != 0 || wave.IsWaveEnded ||
             wave.CurrentWaveNumber != state.CurrentWaveNumber))
        {
            IsSettlementInputLocked = false;
            inputHistory.DiscardPendingInputs();
        }

        wave = new NetworkWaveSnapshot(
            state.RoomId,
            state.ServerTick,
            state.WaveState,
            state.CurrentWaveNumber,
            state.RemainingEnemies,
            state.RemainingSeconds,
            state.IsWaveEnded,
            state.HasBoss);
    }

    /// <summary>复制服务端属性结算消息，避免保存对象池消息引用。</summary>
    public void SetUpgradeState(G2C_UpgradeStateMessage state)
    {
        if (state == null || state.RoomId != RoomId)
        {
            return;
        }

        var options = CopyUpgradeOptions(state.Options);

        if (state.IsOpen) BeginSettlementInputLock();

        upgrade = new NetworkUpgradeSnapshot(
            state.RoomId,
            state.WaveNumber,
            state.IsOpen,
            state.ReadyPlayers,
            state.TotalPlayers,
            state.Gold,
            state.RefreshCost,
            state.RefreshCount,
            options);

        Debug.Log($"[FantasyNetUpgrade] 属性结算状态: Wave={state.WaveNumber}, Open={state.IsOpen}, " +
                  $"Options={options.Count}, Ready={state.ReadyPlayers}/{state.TotalPlayers}");
    }

    /// <summary>把刷新属性 RPC 的结果立即写入快照，避免等待下一条广播才更新界面。</summary>
    public void ApplyUpgradeRefresh(G2C_RefreshUpgradeResponse response)
    {
        if (response == null || upgrade == null)
        {
            return;
        }

        var options = CopyUpgradeOptions(response.Options);

        upgrade = new NetworkUpgradeSnapshot(
            upgrade.RoomId,
            upgrade.WaveNumber,
            upgrade.IsOpen,
            upgrade.ReadyPlayers,
            upgrade.TotalPlayers,
            response.Gold,
            response.RefreshCost,
            response.RefreshCount,
            options);
    }

    /// <summary>复制服务端商店消息，避免保存对象池消息引用。</summary>
    public void SetShopState(G2C_ShopStateMessage state)
    {
        if (state == null || state.RoomId != RoomId)
        {
            return;
        }

        var options = CopyShopOptions(state.Options);

        if (state.IsOpen || state.IsReady) BeginSettlementInputLock();

        shop = new NetworkShopSnapshot(
            state.RoomId,
            state.WaveNumber,
            state.IsOpen,
            state.IsReady,
            state.Gold,
            state.RefreshCost,
            state.RefreshCount,
            state.ReadyPlayers,
            state.TotalPlayers,
            options);

        Debug.Log($"[FantasyNetShop] 商店状态: Wave={state.WaveNumber}, Open={state.IsOpen}, IsReady={state.IsReady}, " +
                  $"Options={options.Count}, Gold={state.Gold}, Ready={state.ReadyPlayers}/{state.TotalPlayers}");
    }

    /// <summary>把刷新商店 RPC 的结果立即写入快照，避免等待下一条广播才更新界面。</summary>
    public void ApplyShopRefresh(G2C_RefreshShopResponse response)
    {
        if (response == null || shop == null)
        {
            return;
        }

        var options = CopyShopOptions(response.Options);

        shop = new NetworkShopSnapshot(
            shop.RoomId,
            shop.WaveNumber,
            shop.IsOpen,
            shop.IsReady,
            response.Gold,
            response.RefreshCost,
            response.RefreshCount,
            shop.ReadyPlayers,
            shop.TotalPlayers,
            options);
    }

    private static List<NetworkUpgradeOptionSnapshot> CopyUpgradeOptions(IReadOnlyList<UpgradeCardState> source)
    {
        var result = new List<NetworkUpgradeOptionSnapshot>();
        if (source == null) return result;
        foreach (var option in source)
            if (option != null && !string.IsNullOrEmpty(option.CardId))
                result.Add(new NetworkUpgradeOptionSnapshot(option.CardId, option.EffectType,
                    option.AttributeType, option.AttributeValue));
        return result;
    }

    private static List<NetworkShopOptionSnapshot> CopyShopOptions(IReadOnlyList<ShopCardState> source)
    {
        var result = new List<NetworkShopOptionSnapshot>();
        if (source == null) return result;
        foreach (var option in source)
            if (option != null && !string.IsNullOrEmpty(option.CardId))
                result.Add(new NetworkShopOptionSnapshot(option.CardId, option.EffectType, option.Price, option.IsLocked));
        return result;
    }

    /// <summary>
    /// 从完整位置快照中找到本地成员，并消费服务端返回的输入确认号。
    /// 当前只删除已确认记录和打印诊断，不修改本地 ECS Transform；这样可以先验证确认链路，
    /// 再在下一步加入有明确边界的状态校正与输入重放。
    /// </summary>
    /// <param name="serverTick">产生这份位置快照的服务端 Tick。</param>
    private void ObserveLocalInputConfirmation(long serverTick)
    {
        if (RoomPlayerId == 0)
        {
            return;
        }

        NetworkPlayerPositionSnapshot localSnapshot = null;
        foreach (var player in positions)
        {
            if (player.RoomPlayerId == RoomPlayerId)
            {
                localSnapshot = player;
                break;
            }
        }

        if (localSnapshot == null)
        {
            return;
        }
        //确认已处理输入 删除输入队列中已经处理的输入
        var removedCount = inputHistory.ConfirmThrough(
            localSnapshot.LastProcessedInputTick);

        //下方是日志检测1没有太大意义
        if (Time.unscaledTime < nextPredictionLogTime)
        {
            return;
        }

        nextPredictionLogTime = Time.unscaledTime + 1f;
        Debug.Log(
            $"[FantasyNetPrediction] 输入确认观察: ServerTick={serverTick}, " +
            $"ConfirmedInputTick={inputHistory.LastConfirmedInputTick}, " +
            $"Removed={removedCount}, PendingInputs={inputHistory.PendingCount}, " +
            $"ServerPosition=({localSnapshot.PositionX:F2},{localSnapshot.PositionZ:F2})");
    }

    /// <summary>
    /// 在每次进入 Play Mode 的最早阶段清理 Fantasy 的静态 Runtime。
    /// 开启 Domain Reload 时静态字段本来会重置；关闭它时不会，因此这里显式释放上一轮的 Scene、Session 和回调，并确保失焦时仍保持网络循环。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime()
    {
        Application.runInBackground = true;
        Instance = null;
        resetPending = true;
        Runtime.OnDestroy();
    }

    /// <summary>
    /// 场景准备完成后重新初始化所有连接测试对象。
    /// 即使项目关闭了 Scene Reload，Unity 仍会执行这个运行时初始化入口，从而补上不会再次触发的 MonoBehaviour.Start 生命周期。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartManagers()
    {
        foreach (var manager in UnityEngine.Object.FindObjectsByType<FantasyNetworkManager>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            if (!manager.Register())
            {
                continue;
            }

            // 关闭 Scene Reload 时，旧的持久化对象不会再次执行 Awake。
            // 每次进入 Play Mode 都重新确认网络适配器存在，避免输入或武器命中意图没有发送出口。
            manager.EnsureInput();

            if (resetPending || (!manager.IsConnected && !manager.IsConnecting))
            {
                manager.ResetAndStart();
            }
        }

        resetPending = false;
    }

    /// <summary>
    /// 兼容普通 Play Mode 生命周期的启动入口。
    /// 当 Scene Reload 开启时 Start 会正常执行；关闭时静态启动入口已先完成同一工作，isConnecting 会阻止重复连接。
    /// </summary>
    private void Start()
    {
        // AfterSceneLoad 会在新一轮 Play Mode 中完成旧实例重置；在此之前不要启动旧连接。
        if (resetPending)
        {
            return;
        }

        if (connectOnStart)
        {
            ConnectAsync().Coroutine();
        }
    }

    /// <summary>
    /// 由 Inspector 按钮或其他测试代码手动启动一次全新连接。
    /// 断线后的旧静态 Scene 不能复用，因此在尚未连接时先清理它，再创建新的 Fantasy Session。
    /// </summary>
    public void Connect()
    {
        if (isConnecting || IsConnected)
        {
            return;
        }

        Runtime.OnDestroy();
        ResetConnection();
        ConnectAsync().Coroutine();
    }

    /// <summary>
    /// 为当前 Play Mode 重置残留的实例字段，并按 Inspector 配置决定是否自动连接。
    /// 这个方法由静态启动入口调用，解决关闭 Domain Reload 与 Scene Reload 后脚本对象和字段跨 Play Mode 保留的问题。
    /// </summary>
    private void ResetAndStart()
    {
        ResetConnection();

        if (connectOnStart && isActiveAndEnabled)
        {
            ConnectAsync().Coroutine();
        }
    }

    /// <summary>
    /// 清空只属于当前 MonoBehaviour 实例的连接快照。
    /// 这是关闭 Scene Reload 时重新进入 Play Mode 所需的最小状态重置；Fantasy 的静态资源已由启动入口释放。
    /// </summary>
    private void ResetConnection()
    {
        session = null;
        isConnecting = false;
        IsConnected = false;
        testSent = false;
        ResetRoom();
        ClearAccountIdentity();
    }

    /// <summary>
    /// 启动一次异步连接。
    /// Fantasy 负责底层 KCP 握手、心跳和 Session 创建；本脚本只维护 Unity 侧可读的状态。
    /// </summary>
    private async FTask ConnectAsync()
    {
        if (isConnecting || IsConnected)
        {
            return;
        }

        isConnecting = true;
        IsConnected = false;

        try
        {
            session = await Runtime.Connect(
                remoteIP,
                remotePort,
                protocol,
                false,
                connectTimeout,
                enableHeartbeat,
                heartbeatInterval,
                heartbeatTimeOut,
                heartbeatTimeOutInterval,
                maxPingSamples,
                OnConnectComplete,
                OnConnectFail,
                OnConnectDisconnect,
                enableReceiveMessageJsonLog);

            Debug.Log($"[FantasyNetTest] 连接请求已创建: {remoteIP}:{remotePort}, 协议={protocol}");
        }
        catch (Exception exception)
        {
            isConnecting = false;
            Debug.LogError($"[FantasyNetTest] 创建连接失败: {exception}");
        }
    }

    /// <summary>
    /// Fantasy 在 KCP 握手完成后调用此回调。
    /// 心跳组件已经在框架内部先创建完成，因此此时才把状态标为 Connected 并发送测试 RPC。
    /// </summary>
    private void OnConnectComplete()
    {
        isConnecting = false;
        IsConnected = true;
        Debug.Log($"[FantasyNetTest] 连接成功: {remoteIP}:{remotePort}, 协议={protocol}");
        SendTest().Coroutine();
    }

    /// <summary>
    /// 连接完成后只发送一次 RPC，用来验证客户端请求、服务端 Handler 和服务端响应三段链路。
    /// </summary>
    private async FTask SendTest()
    {
        if (testSent || session == null || session.IsDisposed)
        {
            return;
        }

        testSent = true;
        var currentSession = session;

        try
        {
            using var response = await currentSession.C2G_TestRequest(testTag);
            Debug.Log($"[FantasyNetTest] 收到测试响应: Tag={response.Tag}, ErrorCode={response.ErrorCode}");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[FantasyNetTest] 测试请求失败: {exception}");
        }
    }

    /// <summary>
    /// Fantasy 在握手失败或连接超时时调用此回调。
    /// 失败不等同于断开：它表示这次连接从未进入 Connected 状态，因此只重置连接中的标记。
    /// </summary>
    private void OnConnectFail()
    {
        isConnecting = false;
        IsConnected = false;
        ResetRoom();
        ClearAccountIdentity();
        Debug.LogError($"[FantasyNetTest] 连接失败: {remoteIP}:{remotePort}");
    }

    /// <summary>
    /// Fantasy 在服务器主动断开或客户端心跳超时时调用此回调。
    /// 本阶段不自动重连，先把断开事实清晰暴露给 ECS 和 Console，避免隐藏网络故障。
    /// </summary>
    private void OnConnectDisconnect()
    {
        isConnecting = false;
        IsConnected = false;
        testSent = false;
        ResetRoom();
        ClearAccountIdentity();
        Debug.Log("[FantasyNetTest] 连接已断开");
    }

    /// <summary>
    /// 场景对象销毁时停止诊断日志并释放 Fantasy 的静态资源。
    /// 开启 Scene Reload 时 Unity 会调用这里；关闭时则由 SubsystemRegistration 完成同等的静态清理。
    /// </summary>
    private void OnDestroy()
    {
        // 重复对象被销毁时不能影响真正的单例和它持有的网络连接。
        if (Instance != this)
        {
            return;
        }

        Instance = null;
        FriendsRuntime.ClearService(friendsRuntimeAdapter);
        friendsRuntimeAdapter = null;
        isConnecting = false;
        IsConnected = false;
        session = null;
        ResetRoom();
        ClearAccountIdentity();
        Runtime.OnDestroy();
    }
}
#endif
