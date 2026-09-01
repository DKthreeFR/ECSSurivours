using Fantasy.Entitas;

namespace Fantasy;

/// <summary>服务端掉落物类型。</summary>
public static class LootDropTypes
{
    public const int Experience = 1;
    public const int Gold = 2;
}

/// <summary>服务端权威保存的一枚经验或金币掉落物。</summary>
public sealed class LootDrop : Entity
{
    public int DropType;
    public float PositionX;
    public float PositionY;
    public float PositionZ;
    public float Value;
    /// <summary>服务端当前选定的吸附目标；0 表示还没有目标。</summary>
    public long AttractedRoomPlayerId;
}
