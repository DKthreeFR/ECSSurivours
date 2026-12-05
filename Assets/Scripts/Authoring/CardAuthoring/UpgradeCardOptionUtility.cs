using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

// 属性卡抽取工具。
// 属性升级面板和 ECS 生成系统都通过这里抽牌，保证“首次展示”和“刷新”使用同一套规则。
public static class UpgradeCardOptionUtility
{
    public const int AttributeOptionCount = 4;

    public static UpgradeCardOption FromShop(ShopCardOption card) => new UpgradeCardOption
    {
        EffectType = card.EffectType, AttributeType = card.AttributeType,
        AttributeValue = card.AttributeValue, Price = card.Price, CardId = card.CardId,
        DisplayName = card.DisplayName, Description = card.Description,
        ItemDescription = card.ItemDescription, WeaponId = card.WeaponId,
        CardConfigEntity = card.CardConfigEntity, WeaponBaseDescription = card.WeaponBaseDescription,
        WeaponUpgradeDescription = card.WeaponUpgradeDescription
    };

    // 从统一卡池中筛选 Attribute 牌堆，再进行本轮无放回抽取。
    public static int DrawAttributeOptions(
        DynamicBuffer<UpgradeCardOption> options,
        DynamicBuffer<UpgradeCardPoolEntry> cardPool,
        uint seed)
    {
        options.Clear();
        if (cardPool.IsEmpty)
        {
            return 0;
        }

        var availableIndices = new NativeList<int>(cardPool.Length, Allocator.Temp);
        for (var cardIndex = 0; cardIndex < cardPool.Length; cardIndex++)
        {
            if (cardPool[cardIndex].PoolType == UpgradeCardPoolType.Attribute)
            {
                availableIndices.Add(cardIndex);
            }
        }

        if (availableIndices.IsEmpty)
        {
            availableIndices.Dispose();
            return 0;
        }

        seed = seed == 0u ? 1u : seed;
        var random = new Random(seed);
        var optionCount = math.min(AttributeOptionCount, availableIndices.Length);
        for (var index = 0; index < optionCount; index++)
        {
            var availableIndex = random.NextInt(availableIndices.Length);
            var cardPoolIndex = availableIndices[availableIndex];
            availableIndices.RemoveAtSwapBack(availableIndex);
            var card = cardPool[cardPoolIndex];
            options.Add(new UpgradeCardOption
            {
                EffectType = card.EffectType,
                AttributeType = card.AttributeType,
                AttributeValue = card.AttributeValue,
                Price = card.Price,
                WeaponId = card.WeaponId,
                CardConfigEntity = card.CardConfigEntity,
                WeaponBaseDescription = card.WeaponBaseDescription,
                WeaponUpgradeDescription = card.WeaponUpgradeDescription,
                CardId = card.CardId,
                DisplayName = card.DisplayName,
                Description = card.Description,
                ItemDescription = card.ItemDescription,
            });
        }

        availableIndices.Dispose();
        return optionCount;
    }
}
