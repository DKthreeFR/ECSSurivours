#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 把服务端下发的当前剩余 A* 路径绘制成 LineRenderer 预测轨迹。
/// 这是表现调试系统，不会计算 A*，也不会写入敌人 Transform。
/// </summary>
[UpdateInGroup(typeof(PresentationSystemGroup))]
[UpdateAfter(typeof(NetworkEnemyPositionSyncSystem))]
public partial class NetworkEnemyPathDebugViewSystem : SystemBase
{
    private readonly Dictionary<long, LineRenderer> lines = new();
    private readonly HashSet<long> seenIds = new();
    private readonly List<long> staleIds = new();
    private GameObject root;
    private Material lineMaterial;

    protected override void OnCreate()
    {
        CreateRenderResources();
    }

    protected override void OnUpdate()
    {
        var settings = NetworkEnemyPathDebugView.Instance;
        if (settings == null || !settings.ShowTrajectories)
        {
            HideAll();
            return;
        }

        EnsureRenderResources();
        root.SetActive(true);
        seenIds.Clear();
        var displayed = 0;

        // LineRenderer 是 Unity 主线程对象，不能放进 Burst Job。
        Entities
            .WithAll<NetworkEnemyTag>()
            .WithoutBurst()
            .ForEach((in NetworkEnemyIdentity identity, in LocalTransform transform,
                in DynamicBuffer<NetworkEnemyPathNode> path) =>
            {
                if (displayed >= settings.MaxDisplayedPaths)
                {
                    return;
                }

                var id = identity.EnemyId;
                seenIds.Add(id);
                var line = GetOrCreateLine(id, settings);
                UpdateLine(line, transform.Position, path, settings.HeightOffset);
                line.enabled = path.Length > 0;
                displayed++;
            })
            .Run();

        staleIds.Clear();
        foreach (var id in lines.Keys)
        {
            if (!seenIds.Contains(id))
            {
                staleIds.Add(id);
            }
        }

        foreach (var id in staleIds)
        {
            RemovePath(id);
        }
    }

    protected override void OnDestroy()
    {
        foreach (var line in lines.Values)
        {
            if (line != null)
            {
                UnityEngine.Object.Destroy(line.gameObject);
            }
        }

        lines.Clear();
        if (lineMaterial != null)
        {
            UnityEngine.Object.Destroy(lineMaterial);
        }

        if (root != null)
        {
            UnityEngine.Object.Destroy(root);
        }
    }

    private LineRenderer GetOrCreateLine(long id, NetworkEnemyPathDebugView settings)
    {
        if (lines.TryGetValue(id, out var existing) && existing != null)
        {
            ApplySettings(existing, settings);
            return existing;
        }

        var lineObject = new GameObject($"NetworkEnemyTrajectory_{id}");
        lineObject.transform.SetParent(root.transform, false);
        var line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = false;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.material = lineMaterial;
        ApplySettings(line, settings);
        lines[id] = line;
        return line;
    }

    private static void UpdateLine(LineRenderer line, float3 currentPosition,
        DynamicBuffer<NetworkEnemyPathNode> path, float heightOffset)
    {
        // 直接写入 LineRenderer，避免每帧创建临时 List 和 Vector3 集合。
        line.positionCount = path.Length + 1;
        var offset = Vector3.up * heightOffset;
        line.SetPosition(0, (Vector3)currentPosition + offset);
        for (var index = 0; index < path.Length; index++)
        {
            line.SetPosition(index + 1, (Vector3)path[index].Position + offset);
        }
    }

    private void RemovePath(long id)
    {
        if (lines.TryGetValue(id, out var line))
        {
            if (line != null)
            {
                UnityEngine.Object.Destroy(line.gameObject);
            }

            lines.Remove(id);
        }

    }

    private void HideAll()
    {
        if (root != null)
        {
            root.SetActive(false);
        }

        foreach (var line in lines.Values)
        {
            if (line != null)
            {
                line.enabled = false;
            }
        }
    }

    private void EnsureRenderResources()
    {
        if (root != null && lineMaterial != null)
        {
            return;
        }

        if (root == null)
        {
            lines.Clear();
        }

        CreateRenderResources();
    }

    private void CreateRenderResources()
    {
        if (root == null)
        {
            root = new GameObject("[NetworkEnemyTrajectoryDebug]");
            root.SetActive(false);
        }

        if (lineMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                lineMaterial = new Material(shader)
                {
                    name = "NetworkEnemyTrajectoryDebugMaterial"
                };
            }
        }
    }

    private static void ApplySettings(LineRenderer line, NetworkEnemyPathDebugView settings)
    {
        line.startColor = settings.PathColor;
        line.endColor = settings.PathColor;
        line.startWidth = settings.LineWidth;
        line.endWidth = settings.LineWidth;
    }
}
#endif
