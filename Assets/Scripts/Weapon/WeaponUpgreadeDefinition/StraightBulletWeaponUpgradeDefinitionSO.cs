using UnityEngine;

[CreateAssetMenu(fileName = "StraightBulletWeaponUpgrade", menuName = "幸存者/武器升级配置/直线子弹武器")]
public class StraightBulletWeaponUpgradeDefinitionSO : WeaponUpgradeDefinitionSO
{
    [Header("武器冷却时间减少")]
    public float CooldownReduction;

    [Header("武器检测范围增加")]
    public float DetectionSizeBonus;

    [Header("武器子弹移动速度增加")]
    public float BulletMoveSpeedBonus;

    [Header("武器子弹伤害增加")]
    public int BulletAttackDamageBonus;
}
