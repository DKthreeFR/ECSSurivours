using System;
using System.Collections.Generic;
using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 服务端敌人攻击模块：近战/Boss 接触攻击、远程子弹和 Boss 环形弹幕。
/// 本模块只判定命中并提交伤害；RoomDamageSimulation 统一修改玩家生命和死亡状态。
/// </summary>
public static class EnemyAttackSimulation
{
    // 近战敌人和 Boss 贴脸攻击使用的水平距离阈值。
    // 这里的距离只计算 X/Z 平面，因为当前联机角色和敌人都在地面上移动。
    private const float ContactRange = 1.05f;

    // 敌人投射物命中目标的近似半径。服务端没有 Unity Physics，
    // 因此用“投射物点到玩家点的水平距离”做简化碰撞判定。
    private const float PlayerHitRadius = 0.55f;

    /// <summary>
    /// 推进一个房间内所有敌人的攻击状态，并推进已有敌人投射物。
    /// 此方法由统一 30Hz 时钟每 3 Tick 调用一次，因此敌人攻击实际以 10Hz 模拟。
    /// serverTime 是统一时钟换算出的“从服务端对局开始累计的秒数”，
    /// 冷却时间只和它比较，不依赖客户端时间或帧率。
    /// </summary>
    public static void Run(Room room, float serverTime)
    {
        foreach (var enemy in room.Enemies.Values)
        {
            // 每个敌人都从服务端 Room 中寻找最近的存活玩家。
            // 客户端的 Transform 不能参与目标选择或伤害判定。
            if (!EnemyTargeting.TryFindNearestLivingPlayer(room, enemy, out var target, out var distance))
            {
                // 没有活着的目标时不攻击；波次系统会在所有玩家死亡时结束对局。
                continue;
            }

            // 敌人类型决定攻击模型：远程敌人只发射子弹，Boss 同时拥有近战和弹幕，
            // 其余普通敌人只进行接触攻击。
            switch (enemy.TypeId)
            {
                case EnemyTypes.Ranged:
                    // NextSpecialAttackTime 是服务端保存的下一次允许攻击时间。
                    // 同时满足“冷却完成”和“目标在射程内”才会创建权威投射物。
                    if (enemy.NextSpecialAttackTime <= serverTime &&
                        distance <= EnemyConstants.RangedAttackRange)
                    {
                        FireProjectile(room, enemy, target, EnemyConstants.RangedAttackDamage,
                            EnemyConstants.RangedProjectileSpeed, EnemyConstants.RangedProjectileLifetime,
                            serverTime + EnemyConstants.RangedAttackCooldown);
                    }
                    break;
                case EnemyTypes.Boss:
                    // Boss 靠近玩家时进行接触伤害，冷却独立于弹幕冷却。
                    if (enemy.NextContactAttackTime <= serverTime && distance <= ContactRange)
                    {
                        RoomDamageSimulation.QueuePlayerDamage(room, target.Id, EnemyConstants.BossContactDamage);
                        enemy.NextContactAttackTime = serverTime + EnemyConstants.BossContactCooldown;
                    }

                    // Boss 不要求目标在特定距离内：冷却结束就朝当前目标发射环形弹幕。
                    if (enemy.NextSpecialAttackTime <= serverTime)
                    {
                        FireBossBarrage(room, enemy, target, serverTime);
                    }
                    break;
                default:
                    // 普通敌人只有接触攻击，命中后先写入服务端伤害缓冲。
                    if (enemy.NextContactAttackTime <= serverTime && distance <= ContactRange)
                    {
                        RoomDamageSimulation.QueuePlayerDamage(room, target.Id, EnemyConstants.NormalContactDamage);
                        enemy.NextContactAttackTime = serverTime + EnemyConstants.NormalContactCooldown;
                    }
                    break;
            }
        }

        // 敌人攻击可能新建投射物；统一在本次 10Hz 模拟的末尾推进全部投射物。
        SimulateProjectiles(room);
    }

    /// <summary>
    /// 生成 Boss 的环形弹幕。
    /// 第一发朝向当前目标，其余子弹在完整圆周上均匀分布。
    /// </summary>
    private static void FireBossBarrage(Room room, Enemy enemy, RoomPlayer target, float serverTime)
    {
        // Atan2 得到敌人指向目标的角度，作为环形弹幕的朝向基准。
        var angleToTarget = MathF.Atan2(target.PositionZ - enemy.PositionZ, target.PositionX - enemy.PositionX);
        // 至少生成一发，避免错误配置 0 发导致除以零。
        var count = Math.Max(1, EnemyConstants.BossBarrageBulletCount);
        // 将完整圆周 2π 平均分成 count 份。
        var step = MathF.Tau / count;
        for (var index = 0; index < count; index++)
        {
            var angle = angleToTarget + step * index;
            // cos/sin 是该发子弹的单位方向；CreateProjectile 再乘速度得到 Velocity。
            CreateProjectile(room, enemy, target.Id, MathF.Cos(angle), MathF.Sin(angle),
                EnemyConstants.BossBarrageDamage, EnemyConstants.BossProjectileSpeed,
                EnemyConstants.BossProjectileLifetime);
        }

        // 所有弹幕子弹共用同一轮特殊攻击冷却。
        enemy.NextSpecialAttackTime = serverTime + EnemyConstants.BossBarrageCooldown;
    }

    /// <summary>
    /// 向当前目标发射一枚直线投射物。远程敌人调用它，Boss 环形弹幕则直接传入方向。
    /// </summary>
    private static void FireProjectile(Room room, Enemy enemy, RoomPlayer target,
        float damage, float speed, float lifetime, float nextAttackTime)
    {
        // 从敌人指向目标的水平向量。
        var dx = target.PositionX - enemy.PositionX;
        var dz = target.PositionZ - enemy.PositionZ;
        var length = MathF.Sqrt(dx * dx + dz * dz);
        if (length <= 0.0001f)
        {
            // 敌人与目标重合时没有可靠的发射方向，跳过这一发。
            return;
        }

        // dx / length、dz / length 将方向归一化，避免“离得远时子弹更快”。
        CreateProjectile(room, enemy, target.Id, dx / length, dz / length, damage, speed, lifetime);
        // 只有成功创建投射物后才进入下一次远程攻击冷却。
        enemy.NextSpecialAttackTime = nextAttackTime;
    }

    /// <summary>
    /// 创建服务端权威投射物实体。
    /// 客户端之后只会收到它的位置和速度快照，用于播放视觉效果，不能自行决定命中。
    /// </summary>
    private static void CreateProjectile(Room room, Enemy enemy, long targetId,
        float directionX, float directionZ, float damage, float speed, float lifetime)
    {
        var projectile = Entity.Create<EnemyProjectile>(room.Scene);
        // 保存所属房间和发射者，便于快照同步、清理与客户端查找对应的视觉子弹。
        projectile.RoomId = room.Id;
        projectile.SourceEnemyId = enemy.Id;
        // 记录本次锁定目标；命中时只检查这一位目标，避免一枚子弹同时伤害所有人。
        projectile.TargetRoomPlayerId = targetId;
        // 子弹从敌人当前的服务端权威坐标出生。
        projectile.PositionX = enemy.PositionX;
        projectile.PositionZ = enemy.PositionZ;
        // 速度 = 单位方向 × 配置速度，单位为世界单位/秒。
        projectile.VelocityX = directionX * speed;
        projectile.VelocityZ = directionZ * speed;
        projectile.Damage = damage;
        // RemainingLifetime 会在每个敌人模拟 Tick 中递减，到 0 后销毁。
        projectile.RemainingLifetime = lifetime;
        room.EnemyProjectiles.Add(projectile.Id, projectile);
    }

    /// <summary>
    /// 推进房间内全部服务端投射物，并收集需要销毁的 ID。
    /// 遍历 Dictionary 时不能直接 Remove，所以先记录 removeIds，循环结束后再删除。
    /// </summary>
    private static void SimulateProjectiles(Room room)
    {
        if (room.EnemyProjectiles.Count == 0)
        {
            return;
        }

        var removeIds = new List<long>();
        foreach (var projectile in room.EnemyProjectiles.Values)
        {
            // 敌人系统的实际频率是 10Hz，因此这里使用 0.1 秒的固定步长。
            projectile.PositionX += projectile.VelocityX * EnemyConstants.TickIntervalSeconds;
            projectile.PositionZ += projectile.VelocityZ * EnemyConstants.TickIntervalSeconds;
            projectile.RemainingLifetime -= EnemyConstants.TickIntervalSeconds;

            if (projectile.RemainingLifetime <= 0f ||
                !room.Members.TryGetValue(projectile.TargetRoomPlayerId, out var target) || target.IsDead)
            {
                // 超时、目标离开房间或目标已经死亡时，投射物都不再有存在意义。
                removeIds.Add(projectile.Id);
                continue;
            }

            // 服务端用投射物当前位置与目标玩家当前位置做圆形近似命中检测。
            var dx = target.PositionX - projectile.PositionX;
            var dz = target.PositionZ - projectile.PositionZ;
            if (dx * dx + dz * dz <= PlayerHitRadius * PlayerHitRadius)
            {
                // 命中只追加伤害；玩家死亡由统一结算阶段处理。
                RoomDamageSimulation.QueuePlayerDamage(room, target.Id, projectile.Damage);
                removeIds.Add(projectile.Id);
            }
        }

        foreach (var id in removeIds)
        {
            if (room.EnemyProjectiles.Remove(id, out var projectile))
            {
                // Dispose 将 Fantasy Entity 归还对象池；客户端会在下一份完整快照中清理视觉子弹。
                projectile.Dispose();
            }
        }
    }
}
