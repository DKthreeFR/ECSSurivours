namespace Fantasy;

/// <summary>
/// 服务端允许的角色和初始武器目录。
/// 服务端不能读取 Unity 的 ScriptableObject 或 Prefab，因此网络 ID 必须在服务端维护一份白名单。
/// 客户端提交的是这些稳定 ID，服务端只接受目录中的组合。
/// </summary>
public static class LoadoutCatalog
{
    public const string PlayerCharacterId = "Player";
    public const string PlayerTwoCharacterId = "PlayerTwo";
    public const string RPlayerCharacterId = "RPlayer";

    public const string StraightWeaponId = "StraightBulletWeapon";
    public const string CircleWeaponId = "CircleBulletWeapon";
    public const string AreaWeaponId = "AreaBulletWeapon";

    /// <summary>
    /// 服务端权威的初始武器伤害目录。
    /// 数值暂时对应 Unity 武器 Definition SO；客户端提交的伤害值永远不会被采用。
    /// </summary>
    public static int GetAttackDamage(string weaponId)
    {
        return weaponId switch
        {
            StraightWeaponId => 100,
            CircleWeaponId => 100,
            AreaWeaponId => 100,
            _ => 0,
        };
    }

    /// <summary>
    /// 返回当前 V1 命中意图使用的服务端合法攻击距离。
    /// 这是对客户端武器检测/攻击范围的服务端近似，不是接受客户端结果的替代品。
    /// </summary>
    public static float GetAttackRange(string weaponId)
    {
        return weaponId switch
        {
            // Straight 的 WeaponDetectionSize 当前为 7；真正的服务端投射物出现后再改为轨迹校验。
            StraightWeaponId => 7f,
            // OrbitDistance=2，再加玩家/敌人约 0.5 的碰撞半径，允许约 3 的中心距离。
            CircleWeaponId => 3f,
            // Area 的客户端检测半径是 AttackRange * 0.5（当前为 2.5），
            // 再加上玩家/敌人碰撞体边缘，中心距离约允许 3。
            AreaWeaponId => 3f,
            _ => 0f,
        };
    }

    /// <summary>判断角色 ID 和武器 ID 是否属于 V1 可用配置。</summary>
    public static bool IsValid(string characterId, string weaponId)
    {
        var validCharacter = characterId == PlayerCharacterId || characterId == PlayerTwoCharacterId ||
                             characterId == RPlayerCharacterId;
        var validWeapon = weaponId == StraightWeaponId || weaponId == CircleWeaponId || weaponId == AreaWeaponId;
        return validCharacter && validWeapon;
    }
}
