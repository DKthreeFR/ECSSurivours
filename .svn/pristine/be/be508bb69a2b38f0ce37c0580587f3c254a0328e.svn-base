#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

/// <summary>掉落物在 ECS 中的纯值显示组件。</summary>
public struct NetworkLootVisual : Unity.Entities.IComponentData
{
    public long DropId;
    public int Type;
    public float Value;
}

/// <summary>标记由网络快照创建的掉落显示实体。</summary>
public struct NetworkLootTag : Unity.Entities.IComponentData { }

/// <summary>记录下一次可以重试拾取的时间，避免服务端位置尚未追上时永久漏拾取。</summary>
public struct NetworkLootPickupCooldown : Unity.Entities.IComponentData
{
    public double NextAttemptTime;
}

/// <summary>正在飞向拾取者的掉落物表现状态。</summary>
public struct NetworkLootPickupAnimation : Unity.Entities.IComponentData
{
    public long RoomPlayerId;
    public float RemainingSeconds;
}

/// <summary>
/// 记录当前由哪名房间玩家吸附这枚掉落物。
/// 锁定后所有客户端都朝同一名玩家播放，避免两个玩家同时靠近时掉落物来回切换。
/// </summary>
public struct NetworkLootAttractedTo : Unity.Entities.IComponentData
{
    public long RoomPlayerId;
}

/// <summary>等待拾取事件到达期间，暂时保留已经从完整快照移除的掉落物。</summary>
public struct NetworkLootMissingSnapshot : Unity.Entities.IComponentData
{
    public float RemainingSeconds;
}

/// <summary>描述网络掉落快照所属房间和服务端 Tick。</summary>
public struct NetworkLootSnapshotState : Unity.Entities.IComponentData
{
    public long RoomId;
    public long ServerTick;
    public bool IsValid;
}

/// <summary>ECS Buffer 中的一枚掉落快照。</summary>
public struct NetworkLootDrop : Unity.Entities.IBufferElementData
{
    public long DropId;
    public int Type;
    public Unity.Mathematics.float3 Position;
    public float Value;
    public long AttractedRoomPlayerId;
}

/// <summary>ECS Bridge 暂存的一次服务端拾取事件。</summary>
public struct NetworkLootPickedEvent : Unity.Entities.IBufferElementData
{
    public long DropId;
    public long RoomPlayerId;
}

/// <summary>把服务端地面坐标转换成掉落物模型中心坐标。</summary>
public static class NetworkLootPresentationConstants
{
    // 单机掉落物使用“玩家/敌人中心高度 - 0.45”的位置；网络层只把这个结果放在显示层。
    public const float CenterHeightAboveGround = 0.57f;
}

/// <summary>网络掉落系统共用的玩家查找和实体销毁工具。</summary>
internal static class NetworkLootUtility
{
    /// <summary>按 RoomPlayerId 找到本地或远端玩家实体。</summary>
    public static bool TryFindPlayer(EntityManager entityManager, long roomPlayerId,
        out Entity entity)
    {
        using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<NetworkRoomPlayer>());
        using var candidates = query.ToEntityArray(Allocator.Temp);
        foreach (var candidate in candidates)
        {
            if (!entityManager.Exists(candidate))
            {
                continue;
            }

            var member = entityManager.GetComponentData<NetworkRoomPlayer>(candidate);
            if (member.IsValid && member.RoomPlayerId == roomPlayerId)
            {
                entity = candidate;
                return true;
            }
        }

        entity = Entity.Null;
        return false;
    }

    /// <summary>销毁掉落根实体及其关联的渲染子实体。</summary>
    public static void DestroyLinked(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity root)
    {
        if (!entityManager.Exists(root))
        {
            return;
        }

        if (!entityManager.HasBuffer<LinkedEntityGroup>(root))
        {
            ecb.DestroyEntity(root);
            return;
        }

        var linked = entityManager.GetBuffer<LinkedEntityGroup>(root);
        for (var index = 0; index < linked.Length; index++)
        {
            if (entityManager.Exists(linked[index].Value))
            {
                ecb.DestroyEntity(linked[index].Value);
            }
        }
    }
}
#endif
