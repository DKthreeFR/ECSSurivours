using Unity.Entities;
using Unity.Mathematics;

public class CardEffect
{
    public static void ApplyEffect(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        if (card.EffectType == UpgradeCardEffectType.Attribute)
        {
            ApplyAttributeEffect(playerEntity, card, ref state);
        }
        else if (card.EffectType == UpgradeCardEffectType.Weapon)
        {
            ApplyWeaponEffect(playerEntity, card, ref state);
        }
        else if (card.EffectType == UpgradeCardEffectType.Item)
        {
            ApplyItemEffect(playerEntity, card, ref state);
        }
    }

    private static void ApplyItemEffect(
        Entity playerEntity,
        UpgradeCardOption card,
        ref SystemState state)
    {
        var entityManager = state.EntityManager;
        if (card.CardConfigEntity != Entity.Null &&
            entityManager.HasBuffer<ItemAttributeEffect>(card.CardConfigEntity))
        {
            var effects = entityManager.GetBuffer<ItemAttributeEffect>(card.CardConfigEntity);
            for (var index = 0; index < effects.Length; index++)
            {
                ApplySingleAttributeEffect(
                    playerEntity,
                    effects[index].AttributeType,
                    effects[index].AttributeValue,
                    ref state);
            }

            return;
        }

        // 兼容旧版未烘焙 ItemEffects 的运行时卡牌数据。
        ApplySingleAttributeEffect(
            playerEntity,
            card.AttributeType,
            card.AttributeValue,
            ref state);
    }

    public static void ApplyAttributeEffect(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        if (card.EffectType != UpgradeCardEffectType.Attribute &&
            card.EffectType != UpgradeCardEffectType.Item)
        {
            return;
        }

        ApplySingleAttributeEffect(
            playerEntity,
            card.AttributeType,
            card.AttributeValue,
            ref state);
    }

    // 实际应用一条属性修改，属性卡和道具卡共同复用这段逻辑。
    private static void ApplySingleAttributeEffect(
        Entity playerEntity,
        UpgradeAttributeType attributeType,
        float attributeValue,
        ref SystemState state)
    {
        switch (attributeType)
        {
            case UpgradeAttributeType.MoveSpeed:
                if (state.EntityManager.HasComponent<CharacterMoveSpeed>(playerEntity))
                {
                    var moveSpeed = state.EntityManager.GetComponentData<CharacterMoveSpeed>(playerEntity);
                    moveSpeed.Value = math.max(0f, moveSpeed.Value + attributeValue);
                    state.EntityManager.SetComponentData(playerEntity, moveSpeed);
                }
                break;

            case UpgradeAttributeType.PickupRange:
            case UpgradeAttributeType.PickupSpeed:
                if (state.EntityManager.HasComponent<PlayerExpPickInfo>(playerEntity))
                {
                    var pickupInfo = state.EntityManager.GetComponentData<PlayerExpPickInfo>(playerEntity);
                    if (attributeType == UpgradeAttributeType.PickupRange)
                    {
                        pickupInfo.AttractionRadius = math.max(0f, pickupInfo.AttractionRadius + attributeValue);
                    }
                    else
                    {
                        pickupInfo.AttractionSpeed = math.max(0f, pickupInfo.AttractionSpeed + attributeValue);
                    }

                    state.EntityManager.SetComponentData(playerEntity, pickupInfo);
                }
                break;

            case UpgradeAttributeType.MaxHealth:
                if (state.EntityManager.HasComponent<CharacterMaxHp>(playerEntity) &&
                    state.EntityManager.HasComponent<CharacterCurrentHp>(playerEntity))
                {
                    var maxHp = state.EntityManager.GetComponentData<CharacterMaxHp>(playerEntity);
                    var currentHp = state.EntityManager.GetComponentData<CharacterCurrentHp>(playerEntity);
                    maxHp.Value = math.max(0f, maxHp.Value + attributeValue);
                    currentHp.Value = math.clamp(currentHp.Value + attributeValue, 0f, maxHp.Value);
                    state.EntityManager.SetComponentData(playerEntity, maxHp);
                    state.EntityManager.SetComponentData(playerEntity, currentHp);
                }
                break;
        }
    }

    //如果是武器类型的卡交给武器自身的处理器
    private static void ApplyWeaponEffect(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        WeaponCardEffectRegistry.TryApply(playerEntity, card, ref state);
    }
}
