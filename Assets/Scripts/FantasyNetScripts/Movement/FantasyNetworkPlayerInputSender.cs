#if FANTASY_UNITY
using Fantasy;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// 将本地 ECS 玩家已经使用的移动方向定时发送给 Fantasy 服务端。
/// 这是网络输入适配层：它运行在 Unity 主线程，可以安全访问 Fantasy Session，
/// 但不把 Session 或网络消息放入 ECS 组件和 Burst Job。
/// </summary>
[DisallowMultipleComponent]
public sealed class FantasyNetworkPlayerInputSender : MonoBehaviour
{
    // 服务端移动模拟为 30Hz，客户端也以同一频率报告“当前仍想往哪里移动”。
    // 这不是要求两边的 Tick 编号相等，而是让服务端稳定且及时获得最新意图。
    private const float InputSendIntervalSeconds = 1f / 30f;
    private const int PlayingRoomState = 2;

    private World world;
    private EntityQuery localPlayerQuery;
    private bool hasLocalPlayerQuery;
    private float sendAccumulator;
    private long nextInputTick;
    private long activeRoomId;
    private long activeRoomPlayerId;
    private float nextDiagnosticTime;

    /// <summary>
    /// 每帧累积真实时间，并在到达网络发送间隔后读取一次本地 ECS 移动方向。
    /// 本地角色仍会按原有 ECS 逻辑立即移动；此脚本只把相同方向报告给服务端。
    /// </summary>
    private void Update()
    {
        var networkManager = FantasyNetworkManager.Instance;
        if (!CanSendInput(networkManager))
        {
            ResetForInactiveRoom();
            return;
        }

        ResetForNewRoom(networkManager);

        sendAccumulator += Time.unscaledDeltaTime;
        //每30hz发送一次输入 没到时间 不发送
        if (sendAccumulator < InputSendIntervalSeconds)
        {
            return;
        }

        // Unity 某一帧卡顿时只补发一次“最新方向”，而不发送过期的历史输入。
        // 服务端当前同样只使用最新输入，所以这样能避免网络包突发堆积。
        sendAccumulator %= InputSendIntervalSeconds;

        if (!TryGetLocalMoveDirection(out var moveDirection))
        {
            return;
        }

        if (networkManager.IsSettlementInputLocked) moveDirection = float3.zero;

        var session = networkManager.Session;
        if (session == null || session.IsDisposed)
        {
            return;
        }

        // CharacterMoveDirection 的 X/Y 分别映射到游戏世界的 X/Z。
        // 因此不能读取 float3.Z；它在当前本地输入系统中始终为 0。
        var inputTick = nextInputTick++;
        //本地记录输入 方便服务器处理后回来回滚重放
        networkManager.RecordInput(inputTick, moveDirection.x, moveDirection.y);
        //发送操作意图
        session.C2G_PlayerInputMessage(
            moveDirection.x,
            moveDirection.y,
            inputTick);

        //输入日志检测打印 无实际意义仅仅用来Debug方便查看客户端是否发送了输入
        LogInputDiagnostic(moveDirection);
    }

    /// <summary>
    /// 判断当前是否存在一个可以发送给服务端的本地玩家。
    /// 大厅阶段不发送移动输入，避免服务端为尚未开局的房间反复输出拒绝日志。
    /// </summary>
    /// <param name="networkManager">持有当前 Fantasy Session 和房间状态的网络管理器。</param>
    /// <returns>连接、房间身份和游戏阶段都有效时返回 true。</returns>
    private static bool CanSendInput(FantasyNetworkManager networkManager)
    {
        return networkManager != null &&
               networkManager.IsConnected &&
               networkManager.Session != null &&
               !networkManager.Session.IsDisposed &&
               networkManager.RoomId != 0 &&
               networkManager.RoomPlayerId != 0 &&
               networkManager.RoomState == PlayingRoomState;
    }

    /// <summary>
    /// 房间未开始、断线或场景切换时丢弃本地的临时输入时钟。
    /// 下一次加入新房间后，新的 RoomPlayer 从 InputTick=0 开始是安全的，
    /// 因为服务端为新 RoomPlayer 初始化 LastReceivedInputTick=-1。
    /// </summary>
    private void ResetForInactiveRoom()
    {
        sendAccumulator = 0f;
        nextInputTick = 0;
        activeRoomId = 0;
        activeRoomPlayerId = 0;
        nextDiagnosticTime = 0f;
    }

    /// <summary>
    /// 在房间成员身份变更后重新开始客户端输入序号。
    /// InputTick 只在“当前客户端和当前 RoomPlayer”的输入序列中有意义，
    /// 它不是全局时间，也不能跨房间复用。
    /// </summary>
    /// <param name="networkManager">当前网络管理器。</param>
    private void ResetForNewRoom(FantasyNetworkManager networkManager)
    {
        if (activeRoomId == networkManager.RoomId &&
            activeRoomPlayerId == networkManager.RoomPlayerId)
        {
            return;
        }

        activeRoomId = networkManager.RoomId;
        activeRoomPlayerId = networkManager.RoomPlayerId;
        sendAccumulator = 0f;
        nextInputTick = 0;
        nextDiagnosticTime = 0f;
    }

    /// <summary>
    /// 从 ECS World 读取唯一 LocalPlayerTag 实体当前的移动方向。
    /// PlayerInputSystem 已经把键盘/手柄输入写入 CharacterMoveDirection，
    /// 所以网络层读取它即可，避免再创建一套独立输入处理导致本地和网络方向不一致。
    /// </summary>
    /// <param name="moveDirection">读取成功时返回角色移动系统正在使用的 X/Y 平面方向。</param>
    /// <returns>当前 ECS World 中恰好存在一个本地玩家时返回 true。</returns>
    private bool TryGetLocalMoveDirection(out float3 moveDirection)
    {
        moveDirection = float3.zero;

        var currentWorld = World.DefaultGameObjectInjectionWorld;
        if (currentWorld == null || !currentWorld.IsCreated)
        {
            return false;
        }

        if (world != currentWorld)
        {
            world = currentWorld;
            localPlayerQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<LocalPlayerTag>(),
                ComponentType.ReadOnly<CharacterMoveDirection>());
            hasLocalPlayerQuery = true;
        }

        if (!hasLocalPlayerQuery || localPlayerQuery.CalculateEntityCount() != 1)
        {
            return false;
        }

        var localPlayer = localPlayerQuery.GetSingletonEntity();
        moveDirection = world.EntityManager
            .GetComponentData<CharacterMoveDirection>(localPlayer).Value;
        return true;
    }

    /// <summary>
    /// 每秒输出一次输入发送诊断，便于确认客户端没有只做本地移动。
    /// 日志频率受限，正常移动时不会以 30Hz 刷满 Unity Console。
    /// </summary>
    /// <param name="moveDirection">刚刚发送给服务端的移动方向。</param>
    private void LogInputDiagnostic(float3 moveDirection)
    {
        if (Time.unscaledTime < nextDiagnosticTime)
        {
            return;
        }

        nextDiagnosticTime = Time.unscaledTime + 1f;
        Debug.Log(
            $"[FantasyNetMovement] 已发送本地输入: InputTick={nextInputTick - 1}, " +
            $"Move=({moveDirection.x:F2},{moveDirection.y:F2})");
    }
}
#endif
