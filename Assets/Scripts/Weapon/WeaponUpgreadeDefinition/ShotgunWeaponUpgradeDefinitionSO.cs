using UnityEngine;

[CreateAssetMenu(fileName = "ShotgunWeaponUpgrade", menuName = "幸存者/武器升级配置/破障霰弹枪")]
public class ShotgunWeaponUpgradeDefinitionSO : WeaponUpgradeDefinitionSO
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
