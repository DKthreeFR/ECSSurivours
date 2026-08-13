using Unity.Entities;
using Unity.Mathematics;
public class CardEffect
{
   // 卡牌选择系统只处理已经烘焙到卡池中的属性卡；武器卡等武器系统完成后再接入。
    public static void ApplyAttributeEffect(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        if (card.EffectType != UpgradeCardEffectType.Attribute)
        {
            return;
        }

        switch (card.AttributeType)
        {
            case UpgradeAttributeType.MoveSpeed:
                if (state.EntityManager.HasComponent<CharacterMoveSpeed>(playerEntity))
                {
                    var moveSpeed = state.EntityManager.GetComponentData<CharacterMoveSpeed>(playerEntity);
                    moveSpeed.Value = math.max(0f, moveSpeed.Value + card.AttributeValue);
                    state.EntityManager.SetComponentData(playerEntity, moveSpeed);
                }
                break;

            case UpgradeAttributeType.PickupRange:
            case UpgradeAttributeType.PickupSpeed:
                if (state.EntityManager.HasComponent<PlayerExpPickInfo>(playerEntity))
                {
                    var pickupInfo = state.EntityManager.GetComponentData<PlayerExpPickInfo>(playerEntity);
                    if (card.AttributeType == UpgradeAttributeType.PickupRange)
                    {
                        pickupInfo.AttractionRadius = math.max(0f, pickupInfo.AttractionRadius + card.AttributeValue);
                    }
                    else
                    {
                        pickupInfo.AttractionSpeed = math.max(0f, pickupInfo.AttractionSpeed + card.AttributeValue);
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
                    maxHp.Value = math.max(0f, maxHp.Value + card.AttributeValue);
                    currentHp.Value = math.clamp(currentHp.Value + card.AttributeValue, 0f, maxHp.Value);
                    state.EntityManager.SetComponentData(playerEntity, maxHp);
                    state.EntityManager.SetComponentData(playerEntity, currentHp);
                }
                break;
        }
    }
}