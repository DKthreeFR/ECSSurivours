#if FANTASY_UNITY
using Fantasy;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 将 ECS 武器写入的网络命中意图发送给 Fantasy Session。
/// 这个脚本不参与目标选择、不扣本地生命；它只是 ECS 与网络 Session 之间的适配边界。
/// </summary>
[DisallowMultipleComponent]
public sealed class NetworkEnemyHitSender : MonoBehaviour
{
    private World world;
    private EntityQuery localPlayerQuery;
    private bool hasQueries;
    private readonly HashSet<long> sentIds = new();

    /// <summary>
    /// 在主线程读取 ECS 命中意图并发送消息。
    /// ECS Job 不能直接操作 Fantasy Session，因此网络消息集中在这里发送。
    /// </summary>
    private void Update()
    {
        var network = FantasyNetworkManager.Instance;
        if (!TryEnsureQueries() || localPlayerQuery.CalculateEntityCount() != 1)
        {
            return;
        }

        var localPlayer = localPlayerQuery.GetSingletonEntity();
        // 网络死亡和发送器可能处于同一渲染帧；即使死亡前已经排队命中意图，
        // 这里也再次检查 CharacterDead，避免死亡玩家继续向服务端发送攻击请求。
        if (world.EntityManager.HasComponent<CharacterDead>(localPlayer) &&
            world.EntityManager.IsComponentEnabled<CharacterDead>(localPlayer))
        {
            if (world.EntityManager.HasBuffer<NetworkEnemyHitIntent>(localPlayer))
            {
                world.EntityManager.GetBuffer<NetworkEnemyHitIntent>(localPlayer).Clear();
            }

            return;
        }

        if (!world.EntityManager.HasBuffer<NetworkEnemyHitIntent>(localPlayer))
        {
            return;
        }

        var buffer = world.EntityManager.GetBuffer<NetworkEnemyHitIntent>(localPlayer);
        if (buffer.Length == 0)
        {
            return;
        }

        // 断线、换房或尚未进入 Playing 时，旧目标已经失效，不能把它们带到下一局。
        if (!CanSendHit(network))
        {
            buffer.Clear();
            return;
        }

        var sentCount = 0;
        sentIds.Clear();
        for (var index = 0; index < buffer.Length; index++)
        {
            var enemyId = buffer[index].EnemyId;
            var weaponId = buffer[index].WeaponId.ToString();
            if (enemyId == 0 || string.IsNullOrEmpty(weaponId) || !sentIds.Add(enemyId))
            {
                continue;
            }

            // 生成代码会从对象池借出消息并在发送后归还。
            // 这是单向 IMessage，不需要 using 或 await 等待命中结果。
            network.Session.C2G_EnemyHitMessage(enemyId, weaponId);
            sentCount++;
        }

        // 意图已经复制到 Fantasy Session，清空 Buffer 防止下一帧重复发送。
        buffer.Clear();
        Debug.Log($"[FantasyNetCombat] 已发送武器命中意图: Count={sentCount}");
    }

    /// <summary>
    /// 确认当前确实处于已连接、已进入房间且游戏进行中的联机状态。
    /// 单机游戏不满足这些条件，因此网络适配器不会发送消息，也不会影响原有单机伤害逻辑。
    /// </summary>
    /// <param name="network">持有当前 Fantasy Session 与房间身份的网络管理器。</param>
    /// <returns>可以向服务端发送攻击意图时返回 true。</returns>
    private static bool CanSendHit(FantasyNetworkManager network)
    {
        return network != null &&
               network.IsConnected &&
               network.Session != null &&
               !network.Session.IsDisposed &&
               network.RoomId != 0 &&
               network.RoomPlayerId != 0 &&
               network.RoomState == 2;
    }

    /// <summary>
    /// 为当前 Default World 缓存查询；Play Mode 重启或场景重建 World 后会自动重新创建。
    /// 查询只读取纯 ECS 组件，不让 Fantasy 网络对象进入任何 ECS 组件。
    /// </summary>
    /// <returns>本帧有可用 ECS World 时返回 true。</returns>
    private bool TryEnsureQueries()
    {
        var currentWorld = World.DefaultGameObjectInjectionWorld;
        if (currentWorld == null || !currentWorld.IsCreated)
        {
            return false;
        }

        if (world == currentWorld && hasQueries)
        {
            return true;
        }

        world = currentWorld;
        localPlayerQuery = world.EntityManager.CreateEntityQuery(
            ComponentType.ReadOnly<LocalPlayerTag>(),
            ComponentType.ReadOnly<LocalTransform>());
        hasQueries = true;
        return true;
    }
}
#endif
