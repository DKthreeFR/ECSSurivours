using System.Collections;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.SocialPlatforms;
using Random = Unity.Mathematics.Random;

#region 组件
// 刷怪配置数据
public struct EnemySpawnData : IComponentData
{
    public Entity EnemyPrefab;      // 敌人预制体实体
    public float SpawnInterval;     // 生成间隔时间
    public float SpawnDistance;     // 生成距离（通常指离玩家的距离）
}

// 刷怪状态数据
public struct EnemySpawnState : IComponentData
{
    public float SpawnTimer;        // 当前计时器 用来记录是否到了能够生成怪物的时间
    public Random Random;           // 随机数种子 (注意：这是 Unity.Mathematics.Random)
}
#endregion

#region Baker阶段
public class EnemySpawnerAuthoring : MonoBehaviour
{
   public GameObject EnemyPrefab;
    public float SpawnInterval;
    // SpawnDistance = 20
    // 无论随机角度如何，怪物都生成在离玩家水平距离正好 20 米的位置。
    public float SpawnDistance;
    public uint RandomSeed;

    private class Baker : Baker<EnemySpawnerAuthoring>
    {
        public override void Bake(EnemySpawnerAuthoring authoring)
        {
            // 获取当前 GameObject 对应的 Entity
            // TransformUsageFlags.None 表示不需要转换坐标数据（如果它只是个逻辑控制器）
            var entity = GetEntity(TransformUsageFlags.None);

            // 添加配置数据组件
            AddComponent(entity, new EnemySpawnData
            {
                // 将 GameObject Prefab 转换为 Entity Prefab
                EnemyPrefab = GetEntity(authoring.EnemyPrefab, TransformUsageFlags.Dynamic),
                SpawnInterval = authoring.SpawnInterval,
                SpawnDistance = authoring.SpawnDistance
            });

            // 添加状态数据组件
            AddComponent(entity, new EnemySpawnState
            {
                SpawnTimer = 0f,
                // 使用种子初始化随机数生成器
                Random = Random.CreateFromIndex(authoring.RandomSeed)
            });
        }
    }
}
#endregion

#region System阶段
public partial struct EnemySpawnSystem : ISystem
{
  

    public void OnCreate(ref SystemState state)
    {
        // 声明依赖关系：确保在 BeginInitializationEntityCommandBufferSystem 之后更新
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
        state.RequireForUpdate<PlayerTag>();
    }
    
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        // 联机时由服务端 Enemy 模块生成敌人；旧的本地固定刷怪器必须停用。
        // 单机没有有效 NetworkPlayerIdentity，因此继续执行原有逻辑。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var networkIdentity) &&
            networkIdentity.IsValid)
        {
            return;
        }

        // 场景启用波次系统后，旧的固定间隔生成器停止工作，避免重复生成敌人。
        if (SystemAPI.HasSingleton<EnemyWaveData>())
        {
            return;
        }

        var deltaTime = SystemAPI.Time.DeltaTime;
        
        // 获取 ECB 系统单例，用于延迟执行实例化命令（保证线程安全）
        var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
        var playerPosition = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;

        // 遍历所有拥有 EnemySpawnState 和 EnemySpawnData 的实体
        foreach (var (spawnState, spawnData) in SystemAPI.Query<RefRW<EnemySpawnState>, EnemySpawnData>())
        {
            // 倒计时减少
            spawnState.ValueRW.SpawnTimer -= deltaTime;

            // 如果时间未到，跳过本次循环
            if (spawnState.ValueRO.SpawnTimer > 0f) continue;

            // 重置计时器
            spawnState.ValueRW.SpawnTimer = spawnData.SpawnInterval;

            // 使用 CommandBuffer 实例化敌人预制体
            var newEnemy = ecb.Instantiate(spawnData.EnemyPrefab);
            
            
            var random = spawnState.ValueRW.Random;

            var spawnAngle  = random.NextFloat(0, math.TAU);
            spawnState.ValueRW.Random = random;

            var spawnOffset = new float3(math.cos(spawnAngle),0f,math.sin(spawnAngle)) * spawnData.SpawnDistance;

            var spawnPoint = playerPosition + spawnOffset;

            var enemyTransform =SystemAPI.GetComponent<LocalTransform>(spawnData.EnemyPrefab);

            enemyTransform.Position = spawnPoint;

            ecb.SetComponent(newEnemy, enemyTransform);

             
        }
    }
}
#endregion
