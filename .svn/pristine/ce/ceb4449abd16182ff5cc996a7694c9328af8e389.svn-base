using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 把 ECS 中敌人的 A* 路径绘制为场景中的 LineRenderer。
/// 该系统只在调试开关打开时更新线路，关闭时不会遍历敌人的路径。
/// </summary>
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial class SinglePlayerAStarDebugViewSystem : SystemBase
{
    // 每个实体对应一条 LineRenderer；实体销毁后在本帧末尾清理。
    private readonly Dictionary<Entity, LineRenderer> lines = new();
    // 本帧实际还存在的实体，用来找出上一帧遗留的线条。
    private readonly HashSet<Entity> seenEntities = new();
    private readonly List<Entity> staleEntities = new();
    private GameObject root;
    private Material lineMaterial;

    protected override void OnCreate()
    {
        // 提前创建根节点和材质，真正显示时只需创建/更新线条。
        CreateRenderResources();
    }

    protected override void OnUpdate()
    {
        var settings = SinglePlayerAStarDebugView.Instance;
        if (settings == null || !settings.ShowPaths ||
            !SystemAPI.TryGetSingleton<SinglePlayerAStarGridState>(out var grid) ||
            !grid.IsReady || !grid.Data.IsCreated)
        {
            // 调试开关关闭时不遍历任何敌人，只隐藏已有线条。
            HideAll();
            return;
        }

        // 场景切换会销毁这个调试根节点，但 ECS World 可能继续存在；发现失效后自动重建。
        EnsureRenderResources();
        root.SetActive(true);
        var displayed = 0;
        seenEntities.Clear();

        // 调试显示使用主线程和 LineRenderer，避免把 GameObject 操作放进 Burst Job。
        Entities
            .WithAll<EnemyTag, SinglePlayerAStarMeleeTag>()
            .WithNone<CharacterDead, NetworkEnemyTag>()
            .WithoutBurst()
            .ForEach((Entity entity, in LocalTransform transform,
                in SinglePlayerAStarAgent agent,
                in DynamicBuffer<SinglePlayerAStarPathNode> path) =>
            {
                if (displayed >= settings.MaxDisplayedPaths)
                {
                    // 超过显示上限的实体仍然正常寻路，只是不画调试线。
                    return;
                }

                seenEntities.Add(entity);
                var line = GetOrCreateLine(entity, settings);
                UpdateLine(line, grid, transform.Position, agent, path);
                line.enabled = true;
                displayed++;
            })
            .Run();

        staleEntities.Clear();
        // 删除死亡、销毁或不再满足查询条件的实体对应的旧线条。
        foreach (var pair in lines)
        {
            if (!seenEntities.Contains(pair.Key))
            {
                staleEntities.Add(pair.Key);
            }
        }

        foreach (var entity in staleEntities)
        {
            if (lines.TryGetValue(entity, out var line))
            {
                if (line != null)
                {
                    UnityEngine.Object.Destroy(line.gameObject);
                }

                lines.Remove(entity);
            }
        }
    }

    protected override void OnDestroy()
    {
        // SystemBase 销毁时释放所有运行时创建的 GameObject 和材质。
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

    private LineRenderer GetOrCreateLine(Entity entity, SinglePlayerAStarDebugView settings)
    {
        if (lines.TryGetValue(entity, out var existing) && existing != null)
        {
            ApplySettings(existing, settings);
            return existing;
        }

        // ECS Entity 不是 UnityEngine.Object，因此用实体 Index 生成可读的对象名。
        var lineObject = new GameObject($"AStarPath_{entity.Index}");
        lineObject.transform.SetParent(root.transform, false);
        var line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = false;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.material = lineMaterial;
        ApplySettings(line, settings);
        lines[entity] = line;
        return line;
    }

    private void EnsureRenderResources()
    {
        // 正常情况下资源已存在；只有场景切换或首次显示才需要重建。
        if (root != null && lineMaterial != null)
        {
            return;
        }

        // 根节点被场景卸载时，旧 LineRenderer 也已经失效，不能继续放在字典中复用。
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
            root = new GameObject("[SinglePlayerAStarDebugPaths]");
            root.SetActive(false);
        }

        if (lineMaterial == null)
        {
            // 优先使用 URP 无光照 Shader；找不到时回退到内置精灵 Shader。
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                lineMaterial = new Material(shader)
                {
                    name = "SinglePlayerAStarDebugMaterial"
                };
            }
        }
    }

    private static void ApplySettings(LineRenderer line, SinglePlayerAStarDebugView settings)
    {
        // 每次复用线条时同步 Inspector 中可能被修改的颜色和宽度。
        line.startColor = settings.PathColor;
        line.endColor = settings.PathColor;
        line.startWidth = settings.LineWidth;
        line.endWidth = settings.LineWidth;
    }

    private static void UpdateLine(LineRenderer line, in SinglePlayerAStarGridState grid,
        float3 position, in SinglePlayerAStarAgent agent,
        in DynamicBuffer<SinglePlayerAStarPathNode> path)
    {
        if (!agent.HasPath || path.IsEmpty)
        {
            // 没有路径时保留线对象但清空点数，避免频繁创建销毁 GameObject。
            line.positionCount = 0;
            return;
        }

        // 第一个点是敌人的实时位置，后面才是尚未走完的 waypoint。
        var pathIndex = math.clamp(agent.PathIndex, 0, path.Length - 1);
        var pointCount = path.Length - pathIndex + 1;
        // 位置 0 是敌人当前位置，剩余位置是尚未走完的路径节点。
        line.positionCount = pointCount;
        line.SetPosition(0, (Vector3)position + Vector3.up * 0.08f);

        for (var index = pathIndex; index < path.Length; index++)
        {
            var world = SinglePlayerAStarGridUtility.CellToWorld(grid, path[index].Cell);
            line.SetPosition(index - pathIndex + 1, (Vector3)world + Vector3.up * 0.08f);
        }
    }

    private void HideAll()
    {
        // 根节点整体隐藏，逐条禁用是为了兼容根节点已被外部修改的情况。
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
}
