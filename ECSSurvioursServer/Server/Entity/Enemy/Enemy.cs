using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 服务端敌人类型。客户端使用同样的数值选择对应的 ECS 敌人预制体。
/// </summary>
public static class EnemyTypes
{
    public const int Normal = 1;
    public const int Ranged = 2;
    public const int Boss = 3;
}

/// <summary>
/// 服务端维护的一名敌人实体。
/// 它不是 Unity 的 ECS Entity，而是 Fantasy 服务端 Entity，负责保存本局敌人的权威状态。
/// </summary>
public sealed class Enemy : Entity
{
    /// <summary>客户端用来选择敌人预制体的类型。</summary>
    public int TypeId;

    /// <summary>服务端权威世界坐标。</summary>
    public float PositionX;
    public float PositionY;
    public float PositionZ;

    /// <summary>服务端权威水平朝向，单位为弧度。</summary>
    public float RotationY;

    /// <summary>该敌人生成时的最大生命值。</summary>
    public int MaxHp;

    /// <summary>服务端当前生命值；小于等于 0 时会从房间敌人列表移除。</summary>
    public int CurrentHp;

    /// <summary>接触攻击下一次允许发生的服务端时间。</summary>
    public float NextContactAttackTime;

    /// <summary>远程攻击或 Boss 弹幕下一次允许发生的服务端时间。</summary>
    public float NextSpecialAttackTime;
}
