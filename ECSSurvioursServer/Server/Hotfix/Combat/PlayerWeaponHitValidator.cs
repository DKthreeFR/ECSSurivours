namespace Fantasy;

/// <summary>验证客户端命中意图并入队；不直接扣血、不处理死亡。</summary>
public static class PlayerWeaponHitValidator
{
    public static bool TryQueue(Room room, RoomPlayer player, C2G_EnemyHitMessage message)
    {
        if (message.RoomId != room.Id || !RoomDamageSimulation.IsCombatActive(room) ||
            player.IsDead || player.CurrentHp <= 0 ||
            message.HitSequence <= player.LastEnemyHitSequence ||
            string.IsNullOrEmpty(message.WeaponId))
        {
            return false;
        }

        var weapon = player.Weapons.Find(item => item.WeaponId == message.WeaponId);
        if (weapon == null || weapon.AttackDamage <= 0 ||
            !room.Enemies.TryGetValue(message.EnemyId, out var enemy) || enemy.CurrentHp <= 0)
        {
            return false;
        }

        var range = weapon.WeaponId switch
        {
            LoadoutCatalog.ShotgunWeaponId => MathF.Max(0.1f, weapon.DetectionSize),
            LoadoutCatalog.StraightWeaponId => MathF.Max(0.1f, weapon.DetectionSize),
            LoadoutCatalog.CircleWeaponId => MathF.Max(0.1f, weapon.OrbitDistance + 1f),
            LoadoutCatalog.AreaWeaponId => MathF.Max(0.1f, weapon.AttackRange * 0.5f + 0.5f),
            _ => 0f
        };
        var dx = enemy.PositionX - player.PositionX;
        var dz = enemy.PositionZ - player.PositionZ;
        if (range <= 0f || !float.IsFinite(range) || !(dx * dx + dz * dz <= range * range))
        {
            return false;
        }

        if (!RoomDamageSimulation.QueueEnemyDamage(room, enemy.Id, weapon.AttackDamage))
        {
            return false;
        }

        // 只排除已经接受的命中序号，不按目标、武器或 Tick 合并掉合法命中。
        player.LastEnemyHitSequence = message.HitSequence;
        room.PendingDamageNumbers.Add(new RoomDamageNumber(player.Id, enemy.Id,
            message.HitSequence, weapon.AttackDamage,
            enemy.PositionX, enemy.PositionY, enemy.PositionZ));
        return true;
    }
}
