using UnityEngine;

[CreateAssetMenu(fileName = "CircleBulletWeaponDefinition", menuName = "幸存者/武器配置/环绕武器")]
public class CircleBulletWeaponDefinitionSO : WeaponDefinitionSO
{
    [Header("武器攻击伤害")]
    public int BulletAttackDamage;

    [Header("武器环绕旋转速度")]
    public float WeaponRotationSpeed = 90f;

    [Header("武器环绕距离玩家的距离")]
    public float WeaponOrbitDistance = 2f;

    [Header("武器环绕数量")]
    public int WeaponOrbitCount = 1;
}
