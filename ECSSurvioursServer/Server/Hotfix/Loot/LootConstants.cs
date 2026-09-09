namespace Fantasy;

/// <summary>当前 V1 与 Unity 敌人预制体保持一致的掉落数值。</summary>
public static class LootConstants
{
    public const float NormalExperience = 1f;
    public const float RangedExperience = 2f;
    public const float BossExperience = 200f;
    
    
    public const int NormalGold = 1;
    public const int RangedGold = 2;
    public const int BossGold = 200;

    /// <summary>返回指定敌人死亡时掉落的经验值。</summary>
    public static float GetExperience(int type) => type switch
    {
        EnemyTypes.Ranged => RangedExperience,
        EnemyTypes.Boss => BossExperience,
        _ => NormalExperience
    };

    /// <summary>返回指定敌人死亡时掉落的金币值。</summary>
    public static int GetGold(int type) => type switch
    {
        EnemyTypes.Ranged => RangedGold,
        EnemyTypes.Boss => BossGold,
        _ => NormalGold
    };
}
