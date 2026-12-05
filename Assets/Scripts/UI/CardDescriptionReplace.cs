using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Entities;

/// <summary>
/// 替换卡牌描述中的占位符，例如 {WeaponAttackDamage}。
/// 找不到对应数据的占位符会保持原样。
/// </summary>
public static class CardDescriptionReplace
{
  #region 替换字段工具方法
  //遍历替换所有占位符
    public static string ReplacePlaceholders(
        string template,
        IReadOnlyDictionary<string, object> values)
    {
        if (string.IsNullOrEmpty(template) || values == null || values.Count == 0)
        {
            return template;
        }

        var result = template;
        foreach (var value in values)
        {
            result = ReplacePlaceholder(result, value.Key, value.Value);
        }

        return result;
    }
    //替换单个占位符 实际替换逻辑
    public static string ReplacePlaceholder(
        string template,
        string key,
        object value)
    {
        if (string.IsNullOrEmpty(template) || string.IsNullOrEmpty(key))
        {
            return template;
        }

        var placeholder = "{" + key + "}";
        return template.Replace(placeholder, FormatValue(value));
    }
    //格式化值  处理浮点数和双精度数
    private static string FormatValue(object value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        if (value is float floatValue)
        {
            return floatValue.ToString("0.##", CultureInfo.InvariantCulture);
        }

        if (value is double doubleValue)
        {
            return doubleValue.ToString("0.##", CultureInfo.InvariantCulture);
        }

        if (value is IFormattable formattable)
        {
            return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        return value.ToString();
    }
#endregion
        //获取武器描述 并完成替换 其中如果没有相对应的字段不会报错 所有有需要添加的替换字段的放在这里就可
    public static string GetWeaponBaseDescription(
        UpgradeCardOption option,
        EntityManager entityManager)
    {
        var template = option.WeaponBaseDescription.ToString();
        if (string.IsNullOrWhiteSpace(template))
        {
            return GetCardDescription(option);
        }

        if (option.CardConfigEntity == Entity.Null ||
            !entityManager.Exists(option.CardConfigEntity))
        {
            return template;
        }

        var values = new Dictionary<string, object>();
        if (entityManager.HasComponent<ShotgunWeaponCardConfig>(option.CardConfigEntity))
        {
            var config = entityManager.GetComponentData<ShotgunWeaponCardConfig>(option.CardConfigEntity);
            values["WeaponAttackDamage"] = config.BaseAttackDamage;
            values["WeaponBulletSpeed"] = config.BaseMoveSpeed;
            values["WeaponCooldown"] = config.BaseCooldown;
            values["WeaponDetectionSize"] = config.BaseDetectionSize;
        }
        else if (entityManager.HasComponent<StraightBulletWeaponCardConfig>(option.CardConfigEntity))
        {
            var config = entityManager.GetComponentData<StraightBulletWeaponCardConfig>(option.CardConfigEntity);
            values["WeaponAttackDamage"] = config.BaseAttackDamage;
            values["WeaponBulletSpeed"] = config.BaseMoveSpeed;
            values["WeaponCooldown"] = config.BaseCooldown;
            values["WeaponDetectionSize"] = config.BaseDetectionSize;
        }
        else if (entityManager.HasComponent<CircleBulletWeaponCardConfig>(option.CardConfigEntity))
        {
            var config = entityManager.GetComponentData<CircleBulletWeaponCardConfig>(option.CardConfigEntity);
            values["WeaponAttackDamage"] = config.BaseAttackDamage;
            values["WeaponRotationSpeed"] = config.BaseRotationSpeed;
            values["WeaponOrbitDistance"] = config.BaseOrbitDistance;
            values["WeaponOrbitCount"] = config.BaseOrbitCount;
        }
        else if (entityManager.HasComponent<AreaBulletWeaponCardConfig>(option.CardConfigEntity))
        {
            var config = entityManager.GetComponentData<AreaBulletWeaponCardConfig>(option.CardConfigEntity);
            values["WeaponAttackDamage"] = config.BaseAttackDamage;
            values["WeaponAttackCooldown"] = config.BaseCooldown;
            values["WeaponAttackRange"] = config.BaseRange;
        }

        return CardDescriptionReplace.ReplacePlaceholders(template, values);
    }
    //获取卡牌描述
    public static string GetCardDescription(UpgradeCardOption option)
    {
        var description = option.Description.ToString();
        if (!string.IsNullOrEmpty(description))
        {
            return description;
        }



        return $"(卡描述为空)";
    }

    // 获取道具卡的专用描述。
    // 如果道具卡尚未填写专用描述，则回退到通用描述，避免 UI 出现空白。
    public static string GetItemDescription(UpgradeCardOption option)
    {
        var itemDescription = option.ItemDescription.ToString();
        if (!string.IsNullOrEmpty(itemDescription))
        {
            return itemDescription;
        }

        return GetCardDescription(option);
    }
    
}
