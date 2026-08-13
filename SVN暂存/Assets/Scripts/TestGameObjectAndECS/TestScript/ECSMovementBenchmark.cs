using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// ECS benchmark entry point. Place this authoring GameObject in a SubScene.
/// Assign the same Cube Prefab used by GameObjectMovementBenchmark. Do not enable both tests together.
/// </summary>
public sealed class ECSMovementBenchmarkAuthoring : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject cubePrefab;
    [SerializeField, Min(1)] private int objectCount = 10_000;
    [SerializeField, Min(0.1f)] private float spacing = 1.2f;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 2f;
    [SerializeField, Min(0.1f)] private float travelDistance = 5f;

    private sealed class Baker : Baker<ECSMovementBenchmarkAuthoring>
    {
        public override void Bake(ECSMovementBenchmarkAuthoring authoring)
        {
            if (authoring.cubePrefab == null)
            {
                return;
            }

            Entity entity = GetEntity(TransformUsageFlags.None);
            AddComponent(entity, new ECSBenchmarkSpawner
            {
                Prefab = GetEntity(authoring.cubePrefab, TransformUsageFlags.Dynamic),
                ObjectCount = authoring.objectCount,
                Spacing = authoring.spacing,
                Speed = authoring.moveSpeed,
                TravelDistance = authoring.travelDistance,
                HasSpawned = false
            });
        }
    }
}

public struct ECSBenchmarkSpawner : IComponentData
{
    public Entity Prefab;
    public int ObjectCount;
    public float Spacing;
    public float Speed;
    public float TravelDistance;
    public bool HasSpawned;
}

public struct ECSBenchmarkMover : IComponentData
{
    public float StartX;
    public float Speed;
    public float Distance;
    public float Direction;
}

public partial struct ECSBenchmarkSpawnSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var ecbSingleton = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        EntityCommandBuffer ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

        foreach (var spawner in SystemAPI.Query<RefRW<ECSBenchmarkSpawner>>())
        {
            if (spawner.ValueRO.HasSpawned)
            {
                continue;
            }

            ECSBenchmarkSpawner data = spawner.ValueRO;
            int columns = (int)math.ceil(math.sqrt(data.ObjectCount));
            float halfWidth = (columns - 1) * data.Spacing * 0.5f;
            LocalTransform prefabTransform = SystemAPI.GetComponent<LocalTransform>(data.Prefab);

            for (int index = 0; index < data.ObjectCount; index++)
            {
                int row = index / columns;
                int column = index % columns;
                float x = column * data.Spacing - halfWidth;
                float z = row * data.Spacing - halfWidth;

                Entity cube = ecb.Instantiate(data.Prefab);
                LocalTransform transform = prefabTransform;
                transform.Position = new float3(x, 0f, z);
                ecb.SetComponent(cube, transform);
                ecb.AddComponent(cube, new ECSBenchmarkMover
                {
                    StartX = x,
                    Speed = data.Speed,
                    Distance = data.TravelDistance,
                    Direction = (index & 1) == 0 ? 1f : -1f
                });
            }

            spawner.ValueRW.HasSpawned = true;
        }
    }
}

[BurstCompile]
public partial struct ECSBenchmarkMoveSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var job = new ECSBenchmarkMoveJob
        {
            DeltaTime = SystemAPI.Time.DeltaTime
        };
        state.Dependency = job.ScheduleParallel(state.Dependency);
    }
}

[BurstCompile]
public partial struct ECSBenchmarkMoveJob : IJobEntity
{
    public float DeltaTime;

    private void Execute(ref LocalTransform transform, ref ECSBenchmarkMover mover)
    {
        float x = transform.Position.x + mover.Direction * mover.Speed * DeltaTime;

        if (math.abs(x - mover.StartX) >= mover.Distance)
        {
            x = mover.StartX + math.sign(x - mover.StartX) * mover.Distance;
            mover.Direction = -mover.Direction;
        }

        transform.Position.x = x;
    }
}
