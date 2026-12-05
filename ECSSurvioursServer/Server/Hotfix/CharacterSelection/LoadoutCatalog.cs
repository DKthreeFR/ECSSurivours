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

    public const string ShotgunWeaponId = "ShotgunWeapon";
    public const string StraightWeaponId = "StraightBulletWeapon";
    public const string CircleWeaponId = "CircleBulletWeapon";
    public const string AreaWeaponId = "AreaBulletWeapon";

    /// <summary>判断角色 ID 和武器 ID 是否属于 V1 可用配置。</summary>
    public static bool IsValid(string characterId, string weaponId)
    {
        var validCharacter = characterId == PlayerCharacterId || characterId == PlayerTwoCharacterId ||
                             characterId == RPlayerCharacterId;
        var validWeapon = weaponId == StraightWeaponId || weaponId == CircleWeaponId || weaponId == AreaWeaponId || weaponId == ShotgunWeaponId;
        return validCharacter && validWeapon;
    }
}
