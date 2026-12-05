using System.Collections.Generic;

namespace Fantasy;

/// <summary>
/// 服务端属性卡目录。它暂时是 V1 的代码配置，后续会替换为 Luban 表读取。
/// 服务端不能读取 Unity 的 ScriptableObject，因此必须维护自己的规则来源。
/// </summary>
public static class UpgradeCardCatalog
{
    public const int AttributeEffectType = 0;
    public const int MoveSpeedAttribute = 0;
    public const int PickupRangeAttribute = 1;
    public const int PickupSpeedAttribute = 2;
    public const int MaxHealthAttribute = 3;

    private static readonly Card[] Cards =
    {
        new("\u589e\u52a0\u79fb\u901f1", MoveSpeedAttribute, 1f),
        new("\u589e\u52a0\u62fe\u53d6\u8303\u56f41", PickupRangeAttribute, 1f),
        new("\u589e\u52a0\u62fe\u53d6\u901f\u5ea61", PickupSpeedAttribute, 1f),
        new("\u589e\u52a0\u6700\u5927\u751f\u547d\u503c1", MaxHealthAttribute, 10f),
    };

    /// <summary>根据稳定 CardId 查找服务端属性卡。</summary>
    public static bool TryGet(string cardId, out Card card)
    {
        foreach (var item in Cards)
        {
            if (item.CardId == cardId)
            {
                card = item;
                return true;
            }
        }

        card = default;
        return false;
    }

    /// <summary>返回本轮属性牌的确定性顺序。</summary>
    public static IReadOnlyList<Card> GetOptions(long roomId, int waveNumber)
    {
        // V1 先返回四张固定属性卡；使用稳定目录避免两个客户端各自随机出不同结果。
        return Cards;
    }

    /// <summary>返回属性刷新后的确定性卡牌顺序。</summary>
    public static IReadOnlyList<Card> GetOptions(long roomId, int waveNumber, long roomPlayerId, int refreshCount)
        => CardRefreshUtility.Rotate(Cards, roomId, waveNumber, roomPlayerId, refreshCount);

    /// <summary>服务端属性卡的纯值定义。</summary>
    public readonly record struct Card(string CardId, int AttributeType, float AttributeValue);
}

/// <summary>共享确定性循环移位与刷新费用，保留现有种子和溢出边界。</summary>
internal static class CardRefreshUtility
{
    public static int NextCost(int cost) => cost > int.MaxValue / 2 ? int.MaxValue : cost * 2;

    public static IReadOnlyList<T> Rotate<T>(T[] cards, long roomId, int waveNumber,
        long roomPlayerId, int refreshCount)
    {
        if (cards.Length == 0 || refreshCount <= 0) return cards;
        var seed = unchecked((ulong)roomId) ^ unchecked((ulong)roomPlayerId);
        seed ^= (ulong)(uint)waveNumber * 2654435761u;
        seed ^= (ulong)(uint)refreshCount * 2246822519u;
        var offset = (int)(seed % (uint)cards.Length);
        var result = new List<T>(cards.Length);
        for (var index = 0; index < cards.Length; index++)
            result.Add(cards[(index + offset) % cards.Length]);
        return result;
    }
}
