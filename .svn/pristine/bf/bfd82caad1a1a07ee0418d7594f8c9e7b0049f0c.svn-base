#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;


/// <summary>
/// Unity 客户端接收服务端推送的房间权威状态。
/// </summary>
public sealed class G2C_RoomStateMessageHandler : Message<G2C_RoomStateMessage>
{
    /// <summary>
    /// 收到房间广播后，把消息交给当前由 UIManager 管理的 RoomPanel。
    /// 网络处理器不自行决定房间状态，只读取服务端发来的公开视图并转交给界面适配层。
    /// </summary>
    /// <param name="session">收到该推送的当前网络 Session。</param>
    /// <param name="message">服务端生成的房间公开状态。</param>
    /// <returns>表示消息处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, G2C_RoomStateMessage message)
    {
        // 成员快照是网络状态，不是 RoomPanel 的私有 UI 状态。
        // 游戏开始后 RoomPanel 会被隐藏；若把数据更新依赖在可见 UI 上，断线广播就无法驱动远端 ECS 清理。
        var networkManager = FantasyNetworkManager.Instance;
        if (networkManager == null)
        {
            Debug.LogWarning("[FantasyNetRoom] 收到房间状态，但当前没有 FantasyNetworkManager。");
            await FTask.CompletedTask;
            return;
        }

        // Session 断线并重新连接后，旧 Session 的延迟消息仍可能进入客户端回调。
        // 先校验连接身份，再校验 RoomId 和当前 RoomPlayerId，避免旧对局触发新一轮场景加载。
        if (!networkManager.IsCurrentSession(session))
        {
            Debug.LogWarning($"[FantasyNetRoom] 忽略旧连接的房间状态: RoomId={message.RoomId}, SessionId={session?.Id}");
            await FTask.CompletedTask;
            return;
        }

        if (!networkManager.IsCurrentRoom(message.RoomId, message.Players))
        {
            Debug.LogWarning(
                $"[FantasyNetRoom] 忽略非当前房间状态: MessageRoomId={message.RoomId}, " +
                $"RoomId={networkManager.RoomId}, " +
                $"RoomPlayerId={networkManager.RoomPlayerId}");
            await FTask.CompletedTask;
            return;
        }

        networkManager.SetState(message.RoomState);
        networkManager.SetMembers(message.Players);

        // 角色选择阶段中 RoomPanel 已被隐藏。正式对局开始的广播必须交给当前选择面板，
        // 这样普通成员也会在服务端确认后进入 GameScene，而不是只让房主切场景。
        if (message.RoomState == 2)
        {
            var selectionPanel = Object.FindFirstObjectByType<CharacterAndWeaponSelectPanel>();
            if (selectionPanel != null)
            {
                selectionPanel.ApplyRoomState(message.RoomState);
                await FTask.CompletedTask;
                return;
            }
        }

        // 创建/加入 RPC 的响应与广播在同一个网络时段到达。这里绝不能直接调用
        // GetPanelAsync：它与 UI 按钮里的 ShowPanelAsync 并发时会绕过 loadingPanels，
        // 从而实例化两个 RoomPanel。统一改为只走 ShowPanel 的单一创建入口。
        var roomPanel = Object.FindFirstObjectByType<RoomPanel>();

        if (roomPanel == null && message.RoomState == 0 && UIManager.Instance != null)
        {
            UIManager.Instance.ShowPanel(UiPanelId.Room);
            await FTask.CompletedTask;
            return;
        }

        if (roomPanel == null)
        {
            await FTask.CompletedTask;
            return;
        }

        roomPanel.ApplyServerRoomState(message);
        await FTask.CompletedTask;
    }
}
#endif
