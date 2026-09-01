#if FANTASY_UNITY
using Unity.Entities;
using UnityEngine;

/// <summary>
/// 将网络身份单例复制到当前本地玩家实体。
/// 网络桥接负责读取 Fantasy 状态，本系统负责把纯数据绑定到 ECS 玩家，避免两个模块互相持有对象引用。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
public partial struct NetworkPlayerIdentityBindingSystem : ISystem
{
    // 只用于避免相同身份每帧重复打印；不参与 ECS 身份绑定。
    private long lastLoggedIdentitySignature;

    /// <summary>
    /// 系统创建时声明它需要网络身份单例；尚未进入房间时仍允许系统运行，以便清理旧身份。
    /// </summary>
    public void OnCreate(ref SystemState state)
    {
        lastLoggedIdentitySignature = long.MinValue;
    }

    /// <summary>
    /// 每帧将当前网络身份写入本地玩家实体，并在断线时标记身份无效。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity))
        {
            return;
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);

        foreach (var (_, playerEntity) in
                 SystemAPI.Query<RefRO<LocalPlayerTag>>().WithEntityAccess())
        {
            // 未连接或尚未进入房间时，不给单机玩家挂网络成员标记。
            // PlayerRespawnSystem 以该组件区分“由服务端决定死亡”的联机玩家；
            // 保持组件不存在，才能让单机继续使用原有复活流程。
            if (!identity.IsValid)
            {
                if (state.EntityManager.HasComponent<NetworkRoomPlayer>(playerEntity))
                {
                    ecb.RemoveComponent<NetworkRoomPlayer>(playerEntity);
                }

                continue;
            }

            if (!state.EntityManager.HasComponent<NetworkRoomPlayer>(playerEntity))
            {
                ecb.AddComponent(playerEntity, new NetworkRoomPlayer
                {
                    RoomId = identity.RoomId,
                    RoomPlayerId = identity.RoomPlayerId,
                    IsValid = identity.IsValid
                });
                continue;
            }

            ecb.SetComponent(playerEntity, new NetworkRoomPlayer
            {
                RoomId = identity.RoomId,
                RoomPlayerId = identity.RoomPlayerId,
                IsValid = identity.IsValid
            });
        }

        ecb.Playback(state.EntityManager);

        var identitySignature = unchecked(identity.RoomId * 31 + identity.RoomPlayerId);
        identitySignature = unchecked(identitySignature * 31 + (identity.IsValid ? 1 : 0));
        if (lastLoggedIdentitySignature != identitySignature)
        {
            lastLoggedIdentitySignature = identitySignature;
            Debug.Log(
                $"[FantasyNetEcs] 本地玩家实体身份已绑定: Valid={identity.IsValid}, " +
                $"RoomId={identity.RoomId}, RoomPlayerId={identity.RoomPlayerId}");
        }
    }
}
#endif
