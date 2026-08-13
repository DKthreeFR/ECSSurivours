using UnityEngine;

// 卡牌效果类型
public enum UpgradeCardEffectType : byte
{
  Attribute = 0,
  Weapon = 1,
}

// 可由 Inspector 创建的升级卡牌定义
[CreateAssetMenu(fileName = "UpgradeCard", menuName = "幸存者/升级卡牌")]
public class UpgradeCardDefinition : ScriptableObject
{
  [Header("卡牌基础信息")]
  public string CardId;
  public string DisplayName;
  [TextArea]
  public string Description;

  [Header("卡牌效果")]
  public UpgradeCardEffectType EffectType;

  [Header("属性加成")]
  public UpgradeAttributeType AttributeType;
  public float AttributeValue;

  [Header("武器配置")]
  public string WeaponId;
  public GameObject WeaponPrefab;
}

// 当前可由卡牌修改的玩家属性
public enum UpgradeAttributeType : byte
{
  MoveSpeed = 0,
  PickupRange = 1,
  PickupSpeed = 2,
  MaxHealth = 3,
}
