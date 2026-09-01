#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;

/// <summary>
/// 本地武器检测到网络敌人后写入的命中意图。
/// 这里只保存服务端 EnemyId 和稳定 WeaponId，不保存伤害值；伤害数值和目标是否合法由服务端决定。
/// </summary>
public struct NetworkEnemyHitIntent : IBufferElementData
{
    public long EnemyId;
    public FixedString64Bytes WeaponId;
}

/// <summary>
/// 确保本地玩家拥有网络命中意图缓冲区。
/// 网络组件通过独立系统添加，不把 Fantasy 依赖塞进单机 PlayerAuthoring。
/// </summary>
[UpdateInGroup(typeof(Unity.Entities.SimulationSystemGroup), OrderFirst = true)]
public partial struct NetworkEnemyHitIntentSetupSystem : ISystem
{
    /// <summary>
    /// 每帧检查本地玩家；首次发现时添加命中意图 Buffer，离线状态也不会影响单机逻辑。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        foreach (var (_, playerEntity) in
                 SystemAPI.Query<RefRO<LocalPlayerTag>>().WithEntityAccess())
        {
            if (!state.EntityManager.HasBuffer<NetworkEnemyHitIntent>(playerEntity))
            {
                ecb.AddBuffer<NetworkEnemyHitIntent>(playerEntity);
            }
        }

        ecb.Playback(state.EntityManager);
    }
}
#endif
