using Unity.Entities;
using Unity.Mathematics;

#region System阶段
// 角色消融系统
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PlayerRespawnSystem))]
[UpdateAfter(typeof(ProcessDamageThisFrameSystem))]
[UpdateBefore(typeof(CharacterDeathSystem))]
public partial struct CharacterDissolveSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>(true);
        var hitFlashLookup = SystemAPI.GetComponentLookup<CharacterHitFlashState>(true);

        // 更新所有角色根实体的消融进度
        foreach (var (amount, dissolveState, entity) in
                 SystemAPI.Query<RefRW<CharacterDissolveAmount>, RefRW<CharacterDissolveState>>()
                     .WithPresent<CharacterDead>()
                     .WithEntityAccess())
        {
            if (!deadLookup.IsComponentEnabled(entity))
            {
                dissolveState.ValueRW.Timer = 0f;
                amount.ValueRW.Value = 0f;
                continue;
            }

            // 致死一击先完成受击闪光；死亡标记仍立即生效以停止角色行为。
            if (hitFlashLookup.HasComponent(entity) &&
                hitFlashLookup[entity].RemainingTime > 0f)
            {
                dissolveState.ValueRW.Timer = 0f;
                amount.ValueRW.Value = 0f;
                continue;
            }

            dissolveState.ValueRW.Timer += deltaTime;
            var duration = math.max(dissolveState.ValueRO.Duration, 0.01f);
            amount.ValueRW.Value = math.saturate(dissolveState.ValueRO.Timer / duration);
        }

        // 非玩家角色消融完成后，启用根实体的销毁标记
        foreach (var (amount, destroyEnabled) in
                 SystemAPI.Query<RefRO<CharacterDissolveAmount>, EnabledRefRW<DestroyEntityFlag>>()
                     .WithAll<CharacterDead>()
                     .WithNone<PlayerTag>())
        {
            if (amount.ValueRO.Value >= 1f)
            {
                destroyEnabled.ValueRW = true;
            }
        }

        // 将根实体的消融进度同步到所有子渲染实体
        var amountLookup = SystemAPI.GetComponentLookup<CharacterDissolveAmount>();
        foreach (var (owner, entity) in
                 SystemAPI.Query<CharacterDissolveOwner>().WithEntityAccess())
        {
            if (!amountLookup.HasComponent(owner.Owner) || !amountLookup.HasComponent(entity))
            {
                continue;
            }

            amountLookup[entity] = amountLookup[owner.Owner];
        }
    }
}
#endregion
