using System;
using System.Collections.Generic;
using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 服务端敌人攻击模块：近战/Boss 接触攻击、远程子弹和 Boss 环形弹幕。
/// 客户端负责本地表现，玩家生命的最终变化以这里的计算为准。
/// </summary>
public static class EnemyAttackSimulation
{
    private const float ContactRange = 1.05f;
    private const float PlayerHitRadius = 0.55f;

    public static void Run(Room room, float serverTime)
    {
        foreach (var enemy in room.Enemies.Values)
        {
            if (!EnemyTargeting.TryFindNearestLivingPlayer(room, enemy, out var target, out var distance))
            {
                continue;
            }

            switch (enemy.TypeId)
            {
                case EnemyTypes.Ranged:
                    if (enemy.NextSpecialAttackTime <= serverTime &&
                        distance <= EnemyConstants.RangedAttackRange)
                    {
                        FireProjectile(room, enemy, target, EnemyConstants.RangedAttackDamage,
                            EnemyConstants.RangedProjectileSpeed, EnemyConstants.RangedProjectileLifetime,
                            serverTime + EnemyConstants.RangedAttackCooldown);
                    }
                    break;
                case EnemyTypes.Boss:
                    if (enemy.NextContactAttackTime <= serverTime && distance <= ContactRange)
                    {
                        DamagePlayer(room, target, EnemyConstants.BossContactDamage);
                        enemy.NextContactAttackTime = serverTime + EnemyConstants.BossContactCooldown;
                    }
                    if (enemy.NextSpecialAttackTime <= serverTime)
                    {
                        FireBossBarrage(room, enemy, target, serverTime);
                    }
                    break;
                default:
                    if (enemy.NextContactAttackTime <= serverTime && distance <= ContactRange)
                    {
                        DamagePlayer(room, target, EnemyConstants.NormalContactDamage);
                        enemy.NextContactAttackTime = serverTime + EnemyConstants.NormalContactCooldown;
                    }
                    break;
            }
        }

        SimulateProjectiles(room);
    }

    private static void FireBossBarrage(Room room, Enemy enemy, RoomPlayer target, float serverTime)
    {
        var angleToTarget = MathF.Atan2(target.PositionZ - enemy.PositionZ, target.PositionX - enemy.PositionX);
        var count = Math.Max(1, EnemyConstants.BossBarrageBulletCount);
        var step = MathF.Tau / count;
        for (var index = 0; index < count; index++)
        {
            var angle = angleToTarget + step * index;
            CreateProjectile(room, enemy, target.Id, MathF.Cos(angle), MathF.Sin(angle),
                EnemyConstants.BossBarrageDamage, EnemyConstants.BossProjectileSpeed,
                EnemyConstants.BossProjectileLifetime);
        }
        enemy.NextSpecialAttackTime = serverTime + EnemyConstants.BossBarrageCooldown;
    }

    private static void FireProjectile(Room room, Enemy enemy, RoomPlayer target,
        float damage, float speed, float lifetime, float nextAttackTime)
    {
        var dx = target.PositionX - enemy.PositionX;
        var dz = target.PositionZ - enemy.PositionZ;
        var length = MathF.Sqrt(dx * dx + dz * dz);
        if (length <= 0.0001f)
        {
            return;
        }

        CreateProjectile(room, enemy, target.Id, dx / length, dz / length, damage, speed, lifetime);
        enemy.NextSpecialAttackTime = nextAttackTime;
    }

    private static void CreateProjectile(Room room, Enemy enemy, long targetId,
        float directionX, float directionZ, float damage, float speed, float lifetime)
    {
        var projectile = Entity.Create<EnemyProjectile>(room.Scene);
        projectile.RoomId = room.Id;
        projectile.SourceEnemyId = enemy.Id;
        projectile.TargetRoomPlayerId = targetId;
        projectile.PositionX = enemy.PositionX;
        projectile.PositionZ = enemy.PositionZ;
        projectile.VelocityX = directionX * speed;
        projectile.VelocityZ = directionZ * speed;
        projectile.Damage = damage;
        projectile.RemainingLifetime = lifetime;
        room.EnemyProjectiles.Add(projectile.Id, projectile);
    }

    private static void SimulateProjectiles(Room room)
    {
        if (room.EnemyProjectiles.Count == 0)
        {
            return;
        }

        var removeIds = new List<long>();
        foreach (var projectile in room.EnemyProjectiles.Values)
        {
            projectile.PositionX += projectile.VelocityX * EnemyConstants.TickIntervalSeconds;
            projectile.PositionZ += projectile.VelocityZ * EnemyConstants.TickIntervalSeconds;
            projectile.RemainingLifetime -= EnemyConstants.TickIntervalSeconds;

            if (projectile.RemainingLifetime <= 0f ||
                !room.Members.TryGetValue(projectile.TargetRoomPlayerId, out var target) || target.IsDead)
            {
                removeIds.Add(projectile.Id);
                continue;
            }

            var dx = target.PositionX - projectile.PositionX;
            var dz = target.PositionZ - projectile.PositionZ;
            if (dx * dx + dz * dz <= PlayerHitRadius * PlayerHitRadius)
            {
                DamagePlayer(room, target, projectile.Damage);
                removeIds.Add(projectile.Id);
            }
        }

        foreach (var id in removeIds)
        {
            if (room.EnemyProjectiles.Remove(id, out var projectile))
            {
                projectile.Dispose();
            }
        }
    }

    private static void DamagePlayer(Room room, RoomPlayer player, float damage)
    {
        if (player.IsDead || damage <= 0f)
        {
            return;
        }

        player.CurrentHp = Math.Max(0, player.CurrentHp - (int)MathF.Round(damage));
        if (player.CurrentHp == 0)
        {
            player.IsDead = true;
            player.RespawnTicksRemaining = (int)MathF.Ceiling(
                PlayerHealthConstants.RespawnDelaySeconds / MovementConstants.TickDeltaTime);
            player.InputMoveX = 0f;
            player.InputMoveZ = 0f;
            Log.Info($"[Combat] Player killed: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                     $"RespawnSeconds={PlayerHealthConstants.RespawnDelaySeconds:0.0}");
            return;
        }

        Log.Info($"[Combat] Enemy damaged player: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"Damage={damage:0}, Hp={player.CurrentHp}/{player.MaxHp}");
    }
}
