using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 处理客户端提交的敌人攻击意图。
/// 客户端只说明“我尝试攻击哪个 EnemyId”；目标是否存在、是否在攻击范围内以及实际扣血，
/// 都由服务端根据房间内保存的权威数据决定。
/// </summary>
public sealed class C2G_EnemyHitMessageHandler : Message<C2G_EnemyHitMessage>
{
    /// <summary>
    /// 从当前 Session 反查攻击者，验证房间、目标和距离后，按服务端配置扣除一次生命。
    /// 这是单向消息，因此成功与否不通过 RPC 返回；客户端会从下一份敌人快照得到权威生命值或死亡移除结果。
    /// </summary>
    /// <param name="session">Fantasy 为当前网络连接维护的服务端 Session。</param>
    /// <param name="message">客户端尝试攻击的 EnemyId 和当前稳定 WeaponId。</param>
    /// <returns>表示本次命中意图处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, C2G_EnemyHitMessage message)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        if (roomManager == null ||
            !roomManager.TryGetRoomPlayer(session, out var room, out var player))
        {
            Log.Warning($"[Combat] Hit ignored: SessionId={session.Id}, reason=Session is not in a valid room");
            await FTask.CompletedTask;
            return;
        }

        if (room.State != Room.PlayingState)
        {
            Log.Warning($"[Combat] Hit ignored: RoomId={room.Id}, reason=Room is not playing");
            await FTask.CompletedTask;
            return;
        }

        if (string.IsNullOrEmpty(message.WeaponId) ||
            !player.Weapons.Exists(weapon => weapon.WeaponId == message.WeaponId))
        {
            Log.Warning($"[Combat] Hit rejected: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                        $"EnemyId={message.EnemyId}, WeaponId={message.WeaponId}, reason=Weapon mismatch");
            await FTask.CompletedTask;
            return;
        }

        if (!TryGetWeapon(player, message.WeaponId, out var weapon))
        {
            Log.Warning($"[Combat] Hit rejected: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                        $"WeaponId={message.WeaponId}, reason=Unknown weapon");
            await FTask.CompletedTask;
            return;
        }

        var attackDamage = weapon.AttackDamage;
        if (attackDamage <= 0)
        {
            await FTask.CompletedTask;
            return;
        }

        if (!room.Enemies.TryGetValue(message.EnemyId, out var enemy) || enemy.CurrentHp <= 0)
        {
            // EnemyId 不在当前房间的字典中时，可能是客户端使用了过期快照或尝试攻击其他房间的目标。
            Log.Warning($"[Combat] Hit ignored: RoomId={room.Id}, EnemyId={message.EnemyId}, reason=Target not found");
            await FTask.CompletedTask;
            return;
        }

        var simulation = session.Scene.GetComponent<EnemySimulationState>();
        var serverTick = simulation?.ServerTick ?? 0;
        if (player.LastEnemyHitServerTick == serverTick &&
            player.LastEnemyHitEnemyId == message.EnemyId)
        {
            // 同一服务端 Tick 内，同一个目标的重复消息只接受一次。
            // 不同 EnemyId 仍可以在同一个 Tick 被范围武器分别命中。
            await FTask.CompletedTask;
            return;
        }

        var attackRange = GetAttackRange(weapon);
        if (!IsWithinHitRange(player, enemy, attackRange))
        {
            Log.Warning($"[Combat] Hit rejected: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                        $"EnemyId={enemy.Id}, WeaponId={message.WeaponId}, Range={attackRange:F1}, " +
                        "reason=Out of range");
            await FTask.CompletedTask;
            return;
        }

        // 只有房间、武器、目标、去重和距离全部校验通过，才会走到这里修改权威生命值。
        // 所有 rejected/ignored 分支都在此之前 return，因此被拒绝的命中不会造成任何伤害。
        player.LastEnemyHitServerTick = serverTick;
        player.LastEnemyHitEnemyId = message.EnemyId;
        enemy.CurrentHp = Math.Max(0, enemy.CurrentHp - attackDamage);

        if (enemy.CurrentHp > 0)
        {
            Log.Info($"[Combat] Hit accepted: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                         $"EnemyId={enemy.Id}, WeaponId={message.WeaponId}, Damage={attackDamage}, " +
                         $"Hp={enemy.CurrentHp}/{enemy.MaxHp}");
            await FTask.CompletedTask;
            return;
        }

        // 死亡的 Enemy 立刻从服务端权威集合删除并释放；下一份完整快照不再包含它，
        // 客户端 NetworkEnemySpawnSystem 因而会销毁对应的远端显示实体。
        LootDropHelper.SpawnForEnemy(room, enemy);
        // 同时清理 A* 为该敌人保存的路径缓存。
        EnemyNavigationSimulation.Remove(enemy.Id);
        room.Enemies.Remove(enemy.Id);
        enemy.Dispose();
        Log.Info($"[Combat] Enemy killed: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"EnemyId={message.EnemyId}");
        await FTask.CompletedTask;
    }

    /// <summary>
    /// 使用服务端保存的玩家和敌人水平坐标验证当前武器的攻击范围。
    /// 只比较 X/Z 是因为当前 V1 角色与敌人都在地面平面移动；绝不使用客户端 Transform 作为判定依据。
    /// </summary>
    /// <param name="player">当前 Session 对应的服务端 RoomPlayer。</param>
    /// <param name="enemy">客户端声称命中的服务端 Enemy。</param>
    /// <returns>目标仍处于允许攻击距离内时返回 true。</returns>
    private static bool IsWithinHitRange(RoomPlayer player, Enemy enemy, float attackRange)
    {
        var offsetX = enemy.PositionX - player.PositionX;
        var offsetZ = enemy.PositionZ - player.PositionZ;
        var distanceSquared = offsetX * offsetX + offsetZ * offsetZ;
        return distanceSquared <= attackRange * attackRange;
    }

    private static bool TryGetWeapon(RoomPlayer player, string weaponId, out RoomWeaponState weapon)
    {
        foreach (var item in player.Weapons)
        {
            if (item.WeaponId == weaponId)
            {
                weapon = item;
                return true;
            }
        }

        weapon = null!;
        return false;
    }

    private static float GetAttackRange(RoomWeaponState weapon)
    {
        return weapon.WeaponId switch
        {
            LoadoutCatalog.StraightWeaponId => MathF.Max(0.1f, weapon.DetectionSize),
            LoadoutCatalog.CircleWeaponId => MathF.Max(0.1f, weapon.OrbitDistance + 1f),
            LoadoutCatalog.AreaWeaponId => MathF.Max(0.1f, weapon.AttackRange * 0.5f + 0.5f),
            _ => 0f
        };
    }
}
