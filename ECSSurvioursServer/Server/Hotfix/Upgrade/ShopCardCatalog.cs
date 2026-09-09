using System;
using System.Collections.Generic;

namespace Fantasy;

/// <summary>
/// 服务端商店目录。商店只允许 Item 和 Weapon 两类卡；属性卡只属于升级结算目录。
/// </summary>
public static class ShopCardCatalog
{
    public const int WeaponEffectType = 1;
    public const int ItemEffectType = 2;

    private static readonly Card[] Cards =
    {
        // 这些 ID 与 Unity UpgradeCardDefinition.CardId 一致，客户端可用本地卡池补齐图标和描述。
        new("HatItem", ItemEffectType, 20, new[]
        {
            new Effect(3, -1f),
            new Effect(0, 5f),
        }),
        new("AreaBulletWeapon", WeaponEffectType, 10, System.Array.Empty<Effect>()),
        new("CircleBulletWeapon", WeaponEffectType, 10, System.Array.Empty<Effect>()),
        new("StraightBulletWeapon", WeaponEffectType, 20, System.Array.Empty<Effect>()),
    };

    /// <summary>根据稳定 CardId 查找商店卡。</summary>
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

    /// <summary>
    /// 判断效果类型是否允许出现在商店。
    /// 属性卡属于独立的升级阶段，不能因为目录配置错误而混入商店。
    /// </summary>
    public static bool IsShopCard(int effectType)
    {
        return effectType == WeaponEffectType || effectType == ItemEffectType;
    }

    /// <summary>创建一把首次获得的服务端武器运行时状态。</summary>
    public static bool TryCreateWeapon(string weaponId, out RoomWeaponState state)
    {
        state = new RoomWeaponState { WeaponId = weaponId, Level = 1 };
        switch (weaponId)
        {
            case "StraightBulletWeapon":
                state.Cooldown = 0.1f;
                state.DetectionSize = 7f;
                state.BulletMoveSpeed = 10f;
                state.AttackDamage = 50;
                return true;
            case "CircleBulletWeapon":
                state.AttackDamage = 50;
                state.RotationSpeed = 360f;
                state.OrbitDistance = 2f;
                state.OrbitCount = 2;
                return true;
            case "AreaBulletWeapon":
                state.AttackDamage = 100;
                state.Cooldown = 0.1f;
                state.AttackRange = 5f;
                return true;
            default:
                state = null!;
                return false;
        }
    }

    /// <summary>把商店武器卡的一次升级应用到已有服务端状态。</summary>
    public static bool UpgradeWeapon(RoomWeaponState state)
    {
        if (state == null)
        {
            return false;
        }

        switch (state.WeaponId)
        {
            case "StraightBulletWeapon":
                state.Cooldown = MathF.Max(0f, state.Cooldown - 0.02f);
                state.DetectionSize = MathF.Max(0f, state.DetectionSize + 5f);
                state.BulletMoveSpeed = MathF.Max(0f, state.BulletMoveSpeed + 10f);
                state.AttackDamage = Math.Max(0, state.AttackDamage + 50);
                break;
            case "CircleBulletWeapon":
                state.AttackDamage = Math.Max(0, state.AttackDamage + 10);
                state.RotationSpeed = MathF.Max(0f, state.RotationSpeed + 50f);
                state.OrbitCount = Math.Max(1, state.OrbitCount + 1);
                break;
            case "AreaBulletWeapon":
                state.AttackDamage = Math.Max(0, state.AttackDamage + 10);
                state.Cooldown = MathF.Max(0f, state.Cooldown - 0.02f);
                state.AttackRange = MathF.Max(0f, state.AttackRange + 1f);
                break;
            default:
                return false;
        }

        state.Level++;
        return true;
    }

    /// <summary>返回当前 V1 商店卡顺序。</summary>
    public static IReadOnlyList<Card> GetOptions(long roomId, int waveNumber) => Cards;

    /// <summary>返回商店刷新后的确定性卡牌顺序。</summary>
    public static IReadOnlyList<Card> GetOptions(long roomId, int waveNumber, long roomPlayerId, int refreshCount)
    {
        if (Cards.Length == 0 || refreshCount <= 0)
        {
            return Cards;
        }

        var result = new List<Card>(Cards.Length);
        var seed = unchecked((ulong)roomId) ^ unchecked((ulong)roomPlayerId);
        seed ^= (ulong)(uint)waveNumber * 2654435761u;
        seed ^= (ulong)(uint)refreshCount * 2246822519u;
        var offset = (int)(seed % (uint)Cards.Length);
        for (var index = 0; index < Cards.Length; index++)
        {
            result.Add(Cards[(index + offset) % Cards.Length]);
        }

        return result;
    }

    /// <summary>服务端商店卡纯值定义。</summary>
    public readonly record struct Card(string CardId, int EffectType, int Price, Effect[] Effects);

    /// <summary>一张商店卡可以包含多条属性修改。</summary>
    public readonly record struct Effect(int AttributeType, float Value);
}
