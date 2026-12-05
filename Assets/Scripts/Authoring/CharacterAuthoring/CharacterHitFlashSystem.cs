using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

/// <summary>角色根实体的短暂受击计时；由单机扣血或联机权威快照触发。</summary>
public struct CharacterHitFlashState : IComponentData
{
    public float RemainingTime;
}

/// <summary>Shader Graph 的逐实体受击强度，零值保持材质原色。</summary>
[MaterialProperty("_HitFlashAmount")]
public struct CharacterHitFlashAmount : IComponentData
{
    public float Value;
}

public static class CharacterHitFlashSettings
{
    public const float DurationSeconds = 0.2f;
    public const float FadeSeconds = 0.12f;
    public const float MaximumAmount = 1f;
}

/// <summary>敌人受击时短暂闪为纯红；致死一击也完成闪光后再消融。</summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ProcessDamageThisFrameSystem))]
[UpdateBefore(typeof(CharacterDissolveSystem))]
public partial struct CharacterHitFlashSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (flashState, flashAmount) in
                 SystemAPI.Query<RefRW<CharacterHitFlashState>, RefRW<CharacterHitFlashAmount>>()
                     .WithNone<PlayerTag>()
                     .WithPresent<CharacterDead>())
        {
            var remaining = math.max(0f, flashState.ValueRO.RemainingTime - deltaTime);
            flashState.ValueRW.RemainingTime = remaining;
            flashAmount.ValueRW.Value =
                CharacterHitFlashSettings.MaximumAmount *
                math.saturate(remaining / CharacterHitFlashSettings.FadeSeconds);
        }

        // 根实体保存一次计时；只有真正渲染的子实体接收材质参数。
        var amountLookup = SystemAPI.GetComponentLookup<CharacterHitFlashAmount>();
        foreach (var (owner, entity) in
                 SystemAPI.Query<CharacterDissolveOwner>().WithEntityAccess())
        {
            if (amountLookup.HasComponent(owner.Owner) && amountLookup.HasComponent(entity))
            {
                var amount = amountLookup[owner.Owner].Value;
                if (amountLookup[entity].Value != amount)
                {
                    amountLookup[entity] = new CharacterHitFlashAmount { Value = amount };
                }
            }
        }
    }
}
