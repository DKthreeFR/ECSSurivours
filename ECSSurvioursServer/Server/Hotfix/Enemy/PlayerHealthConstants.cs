namespace Fantasy;

/// <summary>
/// 联机玩家生命规则。
/// 当前先与 Unity CharacterAuthoring 的默认 100 HP 对齐；后续角色差异化时迁移到配置表。
/// </summary>
public static class PlayerHealthConstants
{
    public const int MaxHp = 200;
    public const float RespawnDelaySeconds = 3f;
}
