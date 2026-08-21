using UnityEngine;

[CreateAssetMenu(fileName = "AreaBulletWeaponDefinition", menuName = "幸存者/武器配置/领域武器")]
public class AreaBulletWeaponDefinitionSO : WeaponDefinitionSO
{
    [Header("领域攻击伤害")]
    public int AttackDamage;

    [Header("领域攻击冷却")]
    public float AttackCooldown = 1f;

    [Header("领域攻击范围")]
    public float AttackRange = 5f;
}
