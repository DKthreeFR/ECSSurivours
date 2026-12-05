using Fantasy.Entitas;
using Fantasy.Network;
using System.Collections.Generic;

namespace Fantasy;

/// <summary>
/// 服务器对一个房间成员的权威记录。
/// 本实体的 Id 由 Fantasy 生成，作为本次服务端运行期间的临时 RoomPlayerId 使用。
/// </summary>
public sealed class RoomPlayer : Entity
{
    /// <summary>每局正式开始时发给每名成员的初始局内金币。</summary>
    public const int InitialMatchGold = 50;

    /// <summary>
    /// 创建该房间成员时绑定的网络 SessionId。
    /// Session 实体开始销毁后，其 EntityReference 会立刻失效；断线生命周期仍需能定位
    /// 这个 RoomPlayer，因此保存一个纯 long 值作为稳定索引，而不在断线时读取 Session 引用。
    /// </summary>
    public long SessionId;

    /// <summary>登录后由服务端确认的公开显示名称。</summary>
    public string UserName = string.Empty;

    /// <summary>
    /// 当前成员所绑定的网络连接。
    /// 后续输入、准备和离开操作都必须从收到消息的 Session 反查成员，不能让客户端自行指定要操作哪位玩家。
    /// </summary>
    public EntityReference<Session> Session;

    /// <summary>
    /// 成员是否已准备。创建房间时默认未准备，准备协议在下一阶段写入此字段。
    /// </summary>
    public bool IsReady;

    /// <summary>
    /// 本局使用的角色稳定 ID。它来自服务端白名单校验后的选择结果，
    /// 不是 Unity 预制体名称，也不是客户端列表下标。
    /// </summary>
    public string CharacterId = string.Empty;

    /// <summary>本局初始武器的稳定 ID，服务端校验后才会写入。</summary>
    public string WeaponId = string.Empty;

    /// <summary>本局已经获得的全部武器运行时状态；首把武器也会写入这里。</summary>
    public readonly List<RoomWeaponState> Weapons = new();

    /// <summary>
    /// 成员是否确认了自己的角色和武器。
    /// 这是角色选择阶段的准备状态，必须与大厅的 <see cref="IsReady"/> 分开保存。
    /// </summary>
    public bool IsLoadoutReady;

    /// <summary>对局结束后是否已经点击重新开始，服务端收到全员确认后会清零。</summary>
    public bool IsRestartReady;

    /// <summary>当前波次属性升级是否已经选择完成。</summary>
    public bool IsUpgradeReady;

    /// <summary>属性选择、商店和等待继续期间禁止移动、吸附与拾取，换波时解除。</summary>
    public bool IsSettlementInputLocked;

    /// <summary>
    /// 当前波次还需要完成的属性选择次数。
    /// 它由经验掉落拾取时递增，选择属性卡后递减；为 0 时直接进入商店。
    /// </summary>
    public int PendingUpgradeSelections;

    /// <summary>服务端发给该成员的当前属性卡 ID 列表。</summary>
    public readonly List<string> UpgradeOptionCardIds = new();

    /// <summary>当前波次属性刷新费用；每次成功刷新后翻倍。</summary>
    public int UpgradeRefreshCost = 1;

    /// <summary>当前波次已经成功刷新的属性次数。</summary>
    public int UpgradeRefreshCount;

    /// <summary>当前波次服务端发给该成员的商店卡 ID 列表。</summary>
    public readonly List<string> ShopOptionCardIds = new();

    /// <summary>当前波次被该成员锁定、刷新时需要保留的商店卡 ID。</summary>
    public readonly HashSet<string> LockedShopCardIds = new();

    /// <summary>当前波次商店刷新费用；每次成功刷新后翻倍。</summary>
    public int ShopRefreshCost = 1;

    /// <summary>当前波次已经成功刷新的商店次数。</summary>
    public int ShopRefreshCount;

    /// <summary>当前波次已经购买的商店卡数量，用于为购买后空出的卡位生成替换牌。</summary>
    public int ShopPurchaseCount;

    /// <summary>当前成员是否已经点击商店继续。</summary>
    public bool IsShopReady;

    /// <summary>
    /// 服务端是否已经为该成员打开本波商店。
    /// 它和 IsShopReady 分开：玩家可能还没打开商店，也可能已经打开但尚未点击继续。
    /// </summary>
    public bool IsShopOpen;

    /// <summary>服务端权威的局内金币。</summary>
    public int Gold;

    /// <summary>服务端权威的当前经验值。</summary>
    public float Experience;

    /// <summary>下一次升级所需经验阈值。</summary>
    public float NextLevelExperience = 130f;

    /// <summary>每次升级后增加的经验阈值。</summary>
    public float ExperiencePerLevel = 130f;

    /// <summary>服务端权威玩家等级。</summary>
    public int Level = 1;

    /// <summary>服务端权威的局内移动速度。</summary>
    public float MoveSpeed;

    /// <summary>服务端权威的局内拾取范围。</summary>
    public float PickupRange;

    /// <summary>服务端权威的局内拾取速度。</summary>
    public float PickupSpeed;

    /// <summary>
    /// 服务端保存的玩家权威位置。
    /// 初始值为世界原点；真正进入游戏后由服务端出生点初始化，之后由服务端移动模拟更新。
    /// </summary>
    public float PositionX;

    /// <summary>服务端保存的玩家权威位置 Y 分量。</summary>
    public float PositionY;

    /// <summary>服务端保存的玩家权威位置 Z 分量。</summary>
    public float PositionZ;

    /// <summary>服务端权威最大生命值。</summary>
    public int MaxHp;

    /// <summary>服务端权威当前生命值。</summary>
    public int CurrentHp;

    /// <summary>当前生命值为零后设置为 true；死亡玩家不再移动或受伤。</summary>
    public bool IsDead;

    /// <summary>
    /// 服务端固定移动 Tick 还需要推进多少次才复活；存活时为 0。
    /// 倒计时由服务端保存，客户端只显示快照中的结果，不能自行决定复活时机。
    /// </summary>
    public int RespawnTicksRemaining;

    /// <summary>
    /// 服务端已经处理的最后一个客户端输入序号。
    /// 客户端后续收到位置快照后，可以据此删除已经得到服务端确认的本地预测输入。
    /// </summary>
    public long LastProcessedInputTick;

    /// <summary>
    /// 客户端最近一次提交的输入方向 X 分量。
    /// Handler 只保存输入意图，后续固定 Tick 系统才会使用它计算权威位置。
    /// </summary>
    public float InputMoveX;

    /// <summary>客户端最近一次提交的输入方向 Z 分量。</summary>
    public float InputMoveZ;

    /// <summary>
    /// 服务端最近一次接收的客户端输入序号。
    /// 它和 LastProcessedInputTick 分开，前者表示已收到，后者表示已进入服务端模拟。
    /// </summary>
    public long LastReceivedInputTick = -1;

    /// <summary>
    /// 最近一次接受的客户端命中序号。KCP 按序投递，重复或更旧的提交直接忽略。
    /// 同一房间重开时保留，允许同一 Tick 的多武器、多子弹命中。
    /// </summary>
    public long LastEnemyHitSequence;

    /// <summary>
    /// 开始结算时立即锁定移动和拾取，清掉进入面板前的移动方向。
    /// </summary>
    public void BeginSettlement()
    {
        IsSettlementInputLocked = true;
        InputMoveX = 0f;
        InputMoveZ = 0f;
    }

    /// <summary>
    /// 新成员、重新开始和进入下一波使用相同的结算初始状态，同时解除输入锁定。
    /// </summary>
    public void ResetSettlementState()
    {
        IsSettlementInputLocked = false;
        IsUpgradeReady = false;
        PendingUpgradeSelections = 0;
        UpgradeOptionCardIds.Clear();
        UpgradeRefreshCost = 1;
        UpgradeRefreshCount = 0;

        IsShopReady = false;
        IsShopOpen = false;
        ShopOptionCardIds.Clear();
        LockedShopCardIds.Clear();
        ShopRefreshCost = 1;
        ShopRefreshCount = 0;
        ShopPurchaseCount = 0;
    }
}

/// <summary>
/// 服务端保存的一把武器运行时数值。
/// 这些字段对应客户端武器 ECS 组件，服务端升级后会把完整值发送给客户端。
/// </summary>
public sealed class RoomWeaponState
{
    // 每把武器独立限频，允许同一玩家的直线枪和霰弹枪在同一 Tick 开火。
    public long LastFireServerTick = -1;
    public string WeaponId = string.Empty;
    public int Level;
    public int AttackDamage;
    public float Cooldown;
    public float DetectionSize;
    public float BulletMoveSpeed;
    public float RotationSpeed;
    public float OrbitDistance;
    public int OrbitCount;
    public float AttackRange;
}
