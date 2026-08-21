using UnityEngine;

// 所有武器配置的共同基类，只保存武器身份和生成用的预制体。
public abstract class WeaponDefinitionSO : ScriptableObject
{
    [Header("武器 ID / 武器名称")]
    public string WeaponId;

    [Header("武器子弹预制体")]
    public BulletAuthoringBase BulletAuthoring;
}
