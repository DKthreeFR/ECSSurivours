using Fantasy.Entitas;

namespace Fantasy;

/// <summary>Loot 模块负责根据敌人死亡结果创建服务端掉落物。</summary>
public static class LootDropHelper
{
    /// <summary>按敌人类型生成一枚经验掉落和一枚金币掉落。</summary>
    public static void SpawnForEnemy(Room room, Enemy enemy)
    {
        var experience = Entity.Create<LootDrop>(room.Scene);
        experience.DropType = LootDropTypes.Experience;
        experience.PositionX = enemy.PositionX;
        // 服务端只保存地面上的权威坐标；-0.45 的视觉偏移属于客户端表现层。
        experience.PositionY = enemy.PositionY;
        experience.PositionZ = enemy.PositionZ;
        experience.Value = LootConstants.GetExperience(enemy.TypeId);
        room.LootDrops.Add(experience.Id, experience);

        var goldValue = LootConstants.GetGold(enemy.TypeId);
        if (goldValue <= 0)
        {
            Log.Info($"[Loot] Spawned: RoomId={room.Id}, EnemyId={enemy.Id}, " +
                     $"ExperienceDropId={experience.Id}, GoldDropId=None");
            return;
        }

        var gold = Entity.Create<LootDrop>(room.Scene);
        gold.DropType = LootDropTypes.Gold;
        gold.PositionX = enemy.PositionX + 0.35f;
        gold.PositionY = enemy.PositionY;
        gold.PositionZ = enemy.PositionZ;
        gold.Value = goldValue;
        room.LootDrops.Add(gold.Id, gold);

        Log.Info($"[Loot] Spawned: RoomId={room.Id}, EnemyId={enemy.Id}, " +
                 $"ExperienceDropId={experience.Id}, GoldDropId={gold.Id}");
    }

    /// <summary>删除并释放一个已经被合法拾取的掉落物。</summary>
    public static bool TryRemove(Room room, long dropId, out LootDrop drop)
    {
        if (!room.LootDrops.TryGetValue(dropId, out drop!))
        {
            return false;
        }

        room.LootDrops.Remove(dropId);
        drop.Dispose();
        return true;
    }
}
