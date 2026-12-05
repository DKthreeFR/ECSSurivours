using Unity.Entities;
using Unity.Collections;

#region 组件
// 卡牌配置实体的通用信息，后续卡牌处理器会通过这个实体读取武器专属配置。
//这里放武器实体组件 用以提取对应组件实体值 或 修改组件实体值 
//在CardAuthoring中的Baker阶段会给这些实体写入值
public struct WeaponCardConfig : IComponentData
{
    public FixedString64Bytes WeaponId;
    public Entity WeaponBulletPrefab;
}

// 直线子弹武器卡牌的基础值和升级值。
public struct StraightBulletWeaponCardConfig : IComponentData
{
    public float BaseCooldown;
    public float BaseDetectionSize;
    public float BaseMoveSpeed;
    public int BaseAttackDamage;
    public float CooldownReduction;
    public float DetectionSizeBonus;
    public float BulletMoveSpeedBonus;
    public int BulletAttackDamageBonus;
}

// 环绕武器卡牌的基础值和升级值。
public struct CircleBulletWeaponCardConfig : IComponentData
{
    public int BaseAttackDamage;
    public float BaseRotationSpeed;
    public float BaseOrbitDistance;
    public int BaseOrbitCount;
    public int AttackDamageBonus;
    public float RotationSpeedBonus;
    public int OrbitCountBonus;
}

// 领域武器卡牌的基础值和升级值。
public struct AreaBulletWeaponCardConfig : IComponentData
{
    public int BaseAttackDamage;
    public float BaseCooldown;
    public float BaseRange;
    public int AttackDamageBonus;
    public float CooldownReduction;
    public float RangeBonus;
}
// 霰弹枪的基础数值与再次购买增量。
public struct ShotgunWeaponCardConfig : IComponentData
{
    public float BaseCooldown;
    public float BaseDetectionSize;
    public float BaseMoveSpeed;
    public int BaseAttackDamage;
    public float CooldownReduction;
    public float DetectionSizeBonus;
    public float BulletMoveSpeedBonus;
    public int BulletAttackDamageBonus;
}
#endregion
