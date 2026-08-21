using UnityEngine;

[CreateAssetMenu(fileName = "StraightBulletWeaponDefinition", menuName = "幸存者/武器配置/直线子弹武器")]
public class StraightBulletWeaponDefinitionSO : WeaponDefinitionSO
{
    [Header("子弹移动速度")]
    public float BulletMoveSpeed;

    [Header("子弹攻击伤害")]
    public int BulletAttackDamage;

    [Header("武器基础冷却")]
    public float WeaponCooldown = 1f;

    [Header("武器基础索敌范围")]
    public float WeaponDetectionSize = 5f;
}
