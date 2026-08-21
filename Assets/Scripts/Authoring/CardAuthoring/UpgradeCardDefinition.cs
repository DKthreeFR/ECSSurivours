using System;
using System.Collections.Generic;
using UnityEngine;

// 卡牌效果类型。
public enum UpgradeCardEffectType : byte
{
    Attribute = 0,
    Weapon = 1,
    Item = 2,
}

// 可在 Inspector 中创建的升级卡牌配置。
[CreateAssetMenu(fileName = "UpgradeCard", menuName = "幸存者/升级卡牌")]
public class UpgradeCardDefinition : ScriptableObject
{
    [Header("————————————卡牌基础信息————————————")]
    public string CardId;
    public string DisplayName;

    [Header("卡牌图标")]
    public Sprite Icon;

    [Header("卡牌类型")]
    public UpgradeCardEffectType EffectType;

    [Header("商店售价")]
    [Min(0)] public int Price = 1;

    [Header("卡牌描述")]
    [TextArea]
    public string Description;





    [Header("————————————属性卡配置————————————")]
    [Header("属性类型")]public UpgradeAttributeType AttributeType;
    [Header("属性值")]public float AttributeValue;

    [Header("————————————道具卡配置————————————")]
        [TextArea(8, 8)]
    [Header("道具卡描述")]
    public string ItemDescription;
    
    [Header("道具多属性效果")]
    [Tooltip("道具卡可以在这里配置多条属性修改。正数为增加，负数为减少。")]
    public List<ItemAttributeEffectConfig> ItemEffects =
        new List<ItemAttributeEffectConfig>();

    [Header("————————————武器配置————————————")]
    [Header("武器配置")]
    public WeaponDefinitionSO WeaponDefinition;
    [Header("武器升级配置")]
    public WeaponUpgradeDefinitionSO WeaponUpgradeDefinition;

    [TextArea(8, 8)]
    [Header("武器首次获得时显示的描述")]
    public string WeaponBaseDescription;

    [TextArea(8, 8)]
    [Header("武器升级时显示的描述")]
    public string WeaponUpgradeDescription;
}

// 道具卡的一条属性修改配置。道具可以通过 ItemEffects 配置任意多条效果。
[Serializable]
public struct ItemAttributeEffectConfig
{
    public UpgradeAttributeType AttributeType;
    public float AttributeValue;
}

// 属性卡可以修改的玩家属性。
public enum UpgradeAttributeType : byte
{
    MoveSpeed = 0,
    PickupRange = 1,
    PickupSpeed = 2,
    MaxHealth = 3,
}
