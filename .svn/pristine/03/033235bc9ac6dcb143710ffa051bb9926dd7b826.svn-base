using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponAndBulletSO", menuName = "幸存者/武器子弹配置")]
public class WeaponAndBulletSO : ScriptableObject
{
    [Header("武器配置列表")]
    public List<WeaponDefinitionSO> WeaponDefinitions = new List<WeaponDefinitionSO>();

    public WeaponDefinitionSO GetWeaponDefinition(string weaponId)
    {
        foreach (var item in WeaponDefinitions)
        {
            if (item != null && item.WeaponId == weaponId)
            {
                return item;
            }
        }

        return null;
    }
}
