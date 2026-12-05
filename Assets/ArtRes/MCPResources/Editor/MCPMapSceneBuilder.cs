#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>为独立的 MapScene 搭建可整体移植的 64 米方形战斗地图。</summary>
public static class MCPMapSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/MapScene.unity";
    private const string AssetRoot = "Assets/ArtRes/MCPResources";
    private const string RootName = "MCP_RelayStation_Map_64m";

    [MenuItem("Tools/MCP Resources/Build Relay Station Map")]
    public static void Build()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlaying)
        {
            Debug.LogError("请在编辑模式打开 MapScene 后再构建地图。");
            return;
        }

        EnsureFolders();
        var floorTexture = CreateFloorTexture();
        var floor = CreateMaterial("Floor_Panels", new Color(0.9f, 0.95f, 1f), 0.18f, 0.18f);
        floor.SetTexture("_BaseMap", floorTexture);
        floor.SetTextureScale("_BaseMap", new Vector2(16f, 16f));
        var lane = CreateMaterial("Lane_Slate", new Color(0.115f, 0.175f, 0.205f), 0.12f, 0.23f);
        var center = CreateMaterial("Center_Slate", new Color(0.075f, 0.115f, 0.14f), 0.24f, 0.28f);
        var wall = CreateMaterial("Wall_Gunmetal", new Color(0.105f, 0.145f, 0.175f), 0.45f, 0.28f);
        var steel = CreateMaterial("Trim_Steel", new Color(0.28f, 0.36f, 0.4f), 0.55f, 0.4f);
        var deep = CreateMaterial("Pillar_Dark", new Color(0.065f, 0.095f, 0.12f), 0.32f, 0.22f);
        var cyan = CreateMaterial("Signal_Cyan", new Color(0.05f, 0.86f, 0.9f), 0f, 0.2f, 2.4f);
        var cyanDim = CreateMaterial("Signal_Cyan_Dim", new Color(0.025f, 0.27f, 0.34f), 0f, 0.15f, 1.3f);
        var amber = CreateMaterial("Warning_Amber", new Color(1f, 0.48f, 0.09f), 0f, 0.15f, 2.1f);
        var meshCenter = CreateRingMesh("Center_Disc", 0f, 5.45f, 96);
        var meshRingWide = CreateRingMesh("Center_Ring_Wide", 5.5f, 6.15f, 96);
        var meshRingFine = CreateRingMesh("Center_Ring_Fine", 7.8f, 7.9f, 96);
        var meshMarker = CreateRingMesh("Sector_Ring", 1.25f, 1.4f, 48);

        var oldRoot = GameObject.Find(RootName);
        if (oldRoot != null && oldRoot.scene == scene)
        {
            Object.DestroyImmediate(oldRoot);
        }

        var root = new GameObject(RootName);
        var groundGroup = NewGroup("01_Ground_And_Lanes", root.transform);
        var centerGroup = NewGroup("02_Central_Combat_Plaza", root.transform);
        var perimeterGroup = NewGroup("03_Perimeter_Boundary", root.transform);
        var landmarksGroup = NewGroup("04_Corner_Landmarks", root.transform);
        var markingsGroup = NewGroup("05_Floor_Signals", root.transform);

        // 64 x 64 米的连续可行走地面。中心 20 米保持完全无碰撞障碍。
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Walkable_Floor_64x64";
        ground.transform.SetParent(groundGroup, false);
        ground.transform.localScale = new Vector3(6.4f, 1f, 6.4f);
        ground.GetComponent<Renderer>().sharedMaterial = floor;
        ground.isStatic = true;

        // 四条宽通路仅是地面色块，不增加碰撞，也不影响敌人绕行。
        AddBox("North_Lane", groundGroup, new Vector3(0, 0.014f, 19), new Vector3(7.2f, 0.025f, 22), lane, false);
        AddBox("South_Lane", groundGroup, new Vector3(0, 0.014f, -19), new Vector3(7.2f, 0.025f, 22), lane, false);
        AddBox("East_Lane", groundGroup, new Vector3(19, 0.014f, 0), new Vector3(22, 0.025f, 7.2f), lane, false);
        AddBox("West_Lane", groundGroup, new Vector3(-19, 0.014f, 0), new Vector3(22, 0.025f, 7.2f), lane, false);
        foreach (var side in new[] { -1f, 1f })
        {
            AddBox("North_Lane_Edge", groundGroup, new Vector3(side * 3.65f, 0.04f, 19), new Vector3(0.08f, 0.018f, 21), cyanDim, false);
            AddBox("South_Lane_Edge", groundGroup, new Vector3(side * 3.65f, 0.04f, -19), new Vector3(0.08f, 0.018f, 21), cyanDim, false);
            AddBox("East_Lane_Edge", groundGroup, new Vector3(19, 0.04f, side * 3.65f), new Vector3(21, 0.018f, 0.08f), cyanDim, false);
            AddBox("West_Lane_Edge", groundGroup, new Vector3(-19, 0.04f, side * 3.65f), new Vector3(21, 0.018f, 0.08f), cyanDim, false);
        }

        AddMesh("Open_Center_Disc", centerGroup, meshCenter, center, 0.045f);
        AddMesh("Inner_Signal_Ring", centerGroup, meshRingWide, cyanDim, 0.06f);
        AddMesh("Outer_Signal_Ring", centerGroup, meshRingFine, cyan, 0.07f);
        for (var i = 0; i < 32; i++)
        {
            var degrees = i * 360f / 32f;
            var radians = degrees * Mathf.Deg2Rad;
            var r = i % 4 == 0 ? 7.2f : 7.45f;
            var tick = AddBox("Ring_Tick_" + i.ToString("00"), centerGroup,
                new Vector3(Mathf.Sin(radians) * r, 0.072f, Mathf.Cos(radians) * r),
                new Vector3(i % 4 == 0 ? 0.18f : 0.08f, 0.014f, i % 4 == 0 ? 0.85f : 0.38f),
                i % 4 == 0 ? cyan : steel, false);
            tick.transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
        }

        // 低矮墙围住战场；角落的立柱位于主要追逐路线之外。
        AddBox("Wall_North", perimeterGroup, new Vector3(0, 0.8f, 32.2f), new Vector3(65.5f, 1.6f, 1.4f), wall, true);
        AddBox("Wall_South", perimeterGroup, new Vector3(0, 0.8f, -32.2f), new Vector3(65.5f, 1.6f, 1.4f), wall, true);
        AddBox("Wall_East", perimeterGroup, new Vector3(32.2f, 0.8f, 0), new Vector3(1.4f, 1.6f, 65.5f), wall, true);
        AddBox("Wall_West", perimeterGroup, new Vector3(-32.2f, 0.8f, 0), new Vector3(1.4f, 1.6f, 65.5f), wall, true);
        AddBox("North_Wall_Cap", perimeterGroup, new Vector3(0, 1.66f, 32.2f), new Vector3(65.5f, 0.13f, 1.55f), steel, false);
        AddBox("South_Wall_Cap", perimeterGroup, new Vector3(0, 1.66f, -32.2f), new Vector3(65.5f, 0.13f, 1.55f), steel, false);
        AddBox("East_Wall_Cap", perimeterGroup, new Vector3(32.2f, 1.66f, 0), new Vector3(1.55f, 0.13f, 65.5f), steel, false);
        AddBox("West_Wall_Cap", perimeterGroup, new Vector3(-32.2f, 1.66f, 0), new Vector3(1.55f, 0.13f, 65.5f), steel, false);

        for (var xSign = -1; xSign <= 1; xSign += 2)
        {
            for (var zSign = -1; zSign <= 1; zSign += 2)
            {
                var x = xSign * 26f;
                var z = zSign * 26f;
                var bay = NewGroup("Corner_Relay_" + (xSign < 0 ? "W" : "E") + (zSign < 0 ? "S" : "N"), landmarksGroup);
                bay.localPosition = new Vector3(x, 0, z);
                AddBox("Footing", bay, new Vector3(0, 0.18f, 0), new Vector3(3.3f, 0.36f, 3.3f), steel, true);
                AddBox("Core", bay, new Vector3(0, 1.22f, 0), new Vector3(1.8f, 1.75f, 1.8f), deep, true);
                AddBox("Top_Cap", bay, new Vector3(0, 2.18f, 0), new Vector3(2.25f, 0.22f, 2.25f), wall, false);
                AddBox("Signal_N", bay, new Vector3(0, 1.63f, 0.93f), new Vector3(1.35f, 0.15f, 0.05f), cyan, false);
                AddBox("Signal_S", bay, new Vector3(0, 1.63f, -0.93f), new Vector3(1.35f, 0.15f, 0.05f), cyan, false);
                AddBox("Signal_E", bay, new Vector3(0.93f, 1.63f, 0), new Vector3(0.05f, 0.15f, 1.35f), cyan, false);
                AddBox("Signal_W", bay, new Vector3(-0.93f, 1.63f, 0), new Vector3(0.05f, 0.15f, 1.35f), cyan, false);
                AddBox("Footing_Trim_N", bay, new Vector3(0, 0.39f, 1.38f), new Vector3(2.8f, 0.05f, 0.12f), amber, false);
                AddBox("Footing_Trim_S", bay, new Vector3(0, 0.39f, -1.38f), new Vector3(2.8f, 0.05f, 0.12f), amber, false);
            }
        }

        // 四角的环形标识和入口提示都贴在地面，不产生额外障碍。
        for (var xSign = -1; xSign <= 1; xSign += 2)
        {
            for (var zSign = -1; zSign <= 1; zSign += 2)
            {
                var marker = AddMesh("Sector_Marker_" + xSign + "_" + zSign,
                    markingsGroup, meshMarker, amber, 0.05f);
                marker.transform.localPosition = new Vector3(xSign * 18f, 0.05f, zSign * 18f);
                for (var stripe = 0; stripe < 3; stripe++)
                {
                    var line = AddBox("Hazard_Stripe", markingsGroup,
                        new Vector3(xSign * (21.5f + stripe * 0.6f), 0.048f, zSign * 21.5f),
                        new Vector3(0.16f, 0.012f, 2.1f), amber, false);
                    line.transform.localRotation = Quaternion.Euler(0, 35f * xSign * zSign, 0);
                }
            }
        }

        // 四边的无碰撞传送门地标，供玩家日后决定实际刷怪点。
        for (var i = 0; i < 4; i++)
        {
            var degrees = i * 90f;
            var radians = degrees * Mathf.Deg2Rad;
            var gate = NewGroup("Gate_Marker_" + i, markingsGroup);
            gate.localPosition = new Vector3(Mathf.Sin(radians) * 27.7f, 0, Mathf.Cos(radians) * 27.7f);
            gate.localRotation = Quaternion.Euler(0, degrees, 0);
            AddBox("Gate_Pad", gate, new Vector3(0, 0.038f, 0), new Vector3(8.2f, 0.03f, 2.15f), center, false);
            for (var j = -2; j <= 2; j++)
            {
                AddBox("Inbound_Chevron_" + j, gate,
                    new Vector3(j * 1.4f, 0.059f, -0.27f),
                    new Vector3(0.72f, 0.014f, 0.14f), j == 0 ? amber : cyan, false);
            }
        }

        BuildObstacles(root.transform, wall, steel, deep, cyanDim, amber);
        ConfigurePreviewCameraAndLight();
        EditorUtility.SetDirty(root);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(new Vector3(0, 0, 0), Quaternion.Euler(55f, 35f, 0f), 86f);
            SceneView.lastActiveSceneView.Repaint();
        }
        Debug.Log("MapScene 已搭建 64 x 64 米 Relay Station 地图；资源位于 " + AssetRoot);
    }

    [MenuItem("Tools/MCP Resources/Add Map Obstacles")]
    public static void AddObstaclesToCurrentScene()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var root = GameObject.Find(RootName);
        if (scene.path != ScenePath || EditorApplication.isPlaying || root == null)
        {
            Debug.LogError("请在编辑模式打开已搭建的 MapScene 后再添加障碍物。");
            return;
        }

        var wall = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Materials/Wall_Gunmetal.mat");
        var steel = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Materials/Trim_Steel.mat");
        var deep = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Materials/Pillar_Dark.mat");
        var cyanDim = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Materials/Signal_Cyan_Dim.mat");
        var amber = AssetDatabase.LoadAssetAtPath<Material>(AssetRoot + "/Materials/Warning_Amber.mat");
        if (wall == null || steel == null || deep == null || cyanDim == null || amber == null)
        {
            Debug.LogError("MCPResources 中的地图材质不完整。");
            return;
        }

        BuildObstacles(root.transform, wall, steel, deep, cyanDim, amber);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("MapScene 已添加 12 组实体障碍物，主通路与中心战斗区保持畅通。");
    }

    [MenuItem("Tools/MCP Resources/Recolor Map Obstacles")]
    public static void RecolorObstaclesInCurrentScene()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var root = GameObject.Find(RootName);
        var obstacleGroup = root == null ? null : root.transform.Find("06_Cover_And_Cargo_Obstacles");
        if (scene.path != ScenePath || EditorApplication.isPlaying || obstacleGroup == null)
        {
            Debug.LogError("请在编辑模式打开含有障碍物的 MapScene 后再设置颜色。");
            return;
        }

        ApplyObstacleColors(obstacleGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("MapScene 障碍物已按四个区域分别着色。");
    }

    [MenuItem("Tools/MCP Resources/Scatter Map Obstacles")]
    public static void ScatterObstaclesInCurrentScene()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var root = GameObject.Find(RootName);
        var obstacleGroup = root == null ? null : root.transform.Find("06_Cover_And_Cargo_Obstacles");
        if (scene.path != ScenePath || EditorApplication.isPlaying || obstacleGroup == null)
        {
            Debug.LogError("请在编辑模式打开含有障碍物的 MapScene 后再调整布局。");
            return;
        }

        ApplyScatteredObstacleLayout(obstacleGroup);
        ApplyObstacleColors(obstacleGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("MapScene 障碍物已改成疏密不一的非对称布局。");
    }

    private static void BuildObstacles(Transform root, Material wall, Material steel,
        Material deep, Material cyanDim, Material amber)
    {
        var old = root.Find("06_Cover_And_Cargo_Obstacles");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var obstacleGroup = NewGroup("06_Cover_And_Cargo_Obstacles", root);

        // 内圈四组矮掩体位于斜向象限，中心半径 10 米内完全无遮挡。
        for (var xSign = -1; xSign <= 1; xSign += 2)
        {
            for (var zSign = -1; zSign <= 1; zSign += 2)
            {
                var cover = NewGroup("Diagonal_Cover_" + (xSign < 0 ? "W" : "E") +
                    (zSign < 0 ? "S" : "N"), obstacleGroup);
                cover.localPosition = new Vector3(xSign * 14f, 0f, zSign * 14f);
                cover.localRotation = Quaternion.Euler(0f, xSign == zSign ? 45f : -45f, 0f);
                AddBox("Floor_Footprint", cover, new Vector3(0f, 0.025f, 0f),
                    new Vector3(5.5f, 0.025f, 1.9f), deep, false);
                AddBox("Solid_Barrier", cover, new Vector3(0f, 0.63f, 0f),
                    new Vector3(4.6f, 1.25f, 1.05f), wall, true);
                AddBox("Armour_Cap", cover, new Vector3(0f, 1.29f, 0f),
                    new Vector3(4.85f, 0.1f, 1.25f), steel, false);
                AddBox("Signal_Strip", cover, new Vector3(0f, 0.96f, -0.55f),
                    new Vector3(3.55f, 0.09f, 0.05f), cyanDim, false);
                for (var end = -1; end <= 1; end += 2)
                {
                    AddBox("Safety_End", cover, new Vector3(end * 2.33f, 0.7f, 0f),
                        new Vector3(0.14f, 1.25f, 1.18f), amber, false);
                }
            }
        }

        // 八组双货箱先生成，再按疏密错落的布局分散到地图各处。
        for (var xSign = -1; xSign <= 1; xSign += 2)
        {
            for (var zSign = -1; zSign <= 1; zSign += 2)
            {
                AddCargoCluster(obstacleGroup, xSign * 23f, zSign * 13f,
                    "Cargo_Outer_X_" + xSign + "_" + zSign, 0f,
                    wall, steel, deep, cyanDim, amber);
                AddCargoCluster(obstacleGroup, xSign * 13f, zSign * 23f,
                    "Cargo_Outer_Z_" + xSign + "_" + zSign, 90f,
                    wall, steel, deep, cyanDim, amber);
            }
        }
        ApplyScatteredObstacleLayout(obstacleGroup);
        ApplyObstacleColors(obstacleGroup);
    }

    private static void ApplyScatteredObstacleLayout(Transform group)
    {
        // 中心环本身留空；其余掩体与货箱散布于内圈、通路两侧和地图外缘。
        PlaceObstacle(group, "Diagonal_Cover_WS", "Scattered_Cover_01", -5.5f, 11.0f, 37f, 0.92f);
        PlaceObstacle(group, "Diagonal_Cover_WN", "Scattered_Cover_02", 13.0f, 5.0f, -22f, 1.08f);
        PlaceObstacle(group, "Diagonal_Cover_ES", "Scattered_Cover_03", -16.0f, -4.5f, 67f, 0.96f);
        PlaceObstacle(group, "Diagonal_Cover_EN", "Scattered_Cover_04", 4.8f, -13.0f, -49f, 1.12f);

        PlaceObstacle(group, "Cargo_Outer_X_-1_-1", "Scattered_Cargo_01", -24.0f, 13.0f, -16f, 0.98f);
        PlaceObstacle(group, "Cargo_Outer_Z_-1_-1", "Scattered_Cargo_02", -8.0f, 25.0f, 18f, 1.06f);
        PlaceObstacle(group, "Cargo_Outer_X_-1_1", "Scattered_Cargo_03", 20.0f, 22.0f, -31f, 1.04f);
        PlaceObstacle(group, "Cargo_Outer_Z_-1_1", "Scattered_Cargo_04", 26.0f, 2.0f, 8f, 0.96f);
        PlaceObstacle(group, "Cargo_Outer_X_1_-1", "Scattered_Cargo_05", -23.0f, -18.0f, 24f, 1.08f);
        PlaceObstacle(group, "Cargo_Outer_Z_1_-1", "Scattered_Cargo_06", -8.0f, -24.0f, -12f, 0.94f);
        PlaceObstacle(group, "Cargo_Outer_X_1_1", "Scattered_Cargo_07", 15.0f, -23.0f, 41f, 1.02f);
        PlaceObstacle(group, "Cargo_Outer_Z_1_1", "Scattered_Cargo_08", -9.0f, -10.0f, -25f, 0.97f);
    }

    private static void PlaceObstacle(Transform group, string originalName, string newName,
        float x, float z, float yaw, float horizontalScale)
    {
        var cluster = group.Find(newName);
        if (cluster == null) cluster = group.Find(originalName);
        if (cluster == null) throw new System.InvalidOperationException("找不到障碍物：" + originalName);
        cluster.name = newName;
        cluster.localPosition = new Vector3(x, 0f, z);
        cluster.localRotation = Quaternion.Euler(0f, yaw, 0f);
        cluster.localScale = new Vector3(horizontalScale, 1f, horizontalScale);
    }

    private static void ApplyObstacleColors(Transform obstacleGroup)
    {
        // 四种颜色交错分布，避免地图看起来被工整地分成四块。
        var palette = new[]
        {
            CreateMaterial("Obstacle_Ochre", new Color(0.68f, 0.43f, 0.14f), 0.2f, 0.25f),
            CreateMaterial("Obstacle_Violet", new Color(0.46f, 0.28f, 0.62f), 0.2f, 0.25f),
            CreateMaterial("Obstacle_Teal", new Color(0.12f, 0.55f, 0.44f), 0.2f, 0.25f),
            CreateMaterial("Obstacle_Blue", new Color(0.17f, 0.38f, 0.68f), 0.2f, 0.25f)
        };
        foreach (Transform cluster in obstacleGroup)
        {
            var index = GetObstacleColorIndex(cluster.name, cluster.localPosition);
            var color = palette[index];
            foreach (var part in new[] { "Solid_Barrier", "Armour_Cap", "Main_Crate", "Main_Lid", "Side_Lid" })
            {
                var piece = cluster.Find(part);
                if (piece != null) piece.GetComponent<Renderer>().sharedMaterial = color;
            }
        }
    }

    private static int GetObstacleColorIndex(string name, Vector3 position)
    {
        switch (name)
        {
            case "Scattered_Cover_01": return 1;
            case "Scattered_Cover_02": return 0;
            case "Scattered_Cover_03": return 2;
            case "Scattered_Cover_04": return 3;
            case "Scattered_Cargo_01": return 3;
            case "Scattered_Cargo_02": return 0;
            case "Scattered_Cargo_03": return 2;
            case "Scattered_Cargo_04": return 1;
            case "Scattered_Cargo_05": return 0;
            case "Scattered_Cargo_06": return 2;
            case "Scattered_Cargo_07": return 1;
            case "Scattered_Cargo_08": return 3;
            default: return (position.x > 0f ? 1 : 0) + (position.z > 0f ? 2 : 0);
        }
    }

    private static void AddCargoCluster(Transform parent, float x, float z, string name,
        float rotation, Material wall, Material steel, Material deep, Material cyanDim,
        Material amber)
    {
        var cluster = NewGroup(name, parent);
        cluster.localPosition = new Vector3(x, 0f, z);
        cluster.localRotation = Quaternion.Euler(0f, rotation, 0f);
        AddBox("Loading_Mark", cluster, new Vector3(0.6f, 0.025f, 0f),
            new Vector3(5.3f, 0.024f, 3.5f), deep, false);
        AddBox("Main_Crate", cluster, new Vector3(0f, 0.8f, 0f),
            new Vector3(2.45f, 1.6f, 2.45f), wall, true);
        AddBox("Main_Lid", cluster, new Vector3(0f, 1.65f, 0f),
            new Vector3(2.65f, 0.11f, 2.65f), steel, false);
        AddBox("Main_Signal", cluster, new Vector3(0f, 1.1f, -1.25f),
            new Vector3(1.55f, 0.11f, 0.05f), cyanDim, false);
        AddBox("Side_Crate", cluster, new Vector3(2.1f, 0.57f, 0.65f),
            new Vector3(1.3f, 1.14f, 1.3f), deep, true);
        AddBox("Side_Lid", cluster, new Vector3(2.1f, 1.18f, 0.65f),
            new Vector3(1.42f, 0.09f, 1.42f), steel, false);
        AddBox("Safety_Mark", cluster, new Vector3(2.1f, 0.42f, -0.02f),
            new Vector3(0.85f, 0.14f, 0.05f), amber, false);
    }

    private static Transform NewGroup(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject AddBox(string name, Transform parent, Vector3 position,
        Vector3 scale, Material material, bool collision)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        if (!collision)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        go.isStatic = true;
        return go;
    }

    private static GameObject AddMesh(string name, Transform parent, Mesh mesh,
        Material material, float height)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0, height, 0);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        go.isStatic = true;
        return go;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(AssetRoot))
            AssetDatabase.CreateFolder("Assets/ArtRes", "MCPResources");
        foreach (var folder in new[] { "Materials", "Meshes", "Textures" })
        {
            if (!AssetDatabase.IsValidFolder(AssetRoot + "/" + folder))
                AssetDatabase.CreateFolder(AssetRoot, folder);
        }
    }

    private static Material CreateMaterial(string name, Color color, float metallic,
        float smoothness, float emission = 0f)
    {
        var path = AssetRoot + "/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (emission > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D CreateFloorTexture()
    {
        var path = AssetRoot + "/Textures/FloorPanel_4m.png";
        var pixels = new Color32[256 * 256];
        for (var y = 0; y < 256; y++)
        {
            for (var x = 0; x < 256; x++)
            {
                var noise = ((x * 17 + y * 31 + (x * y) % 61) % 9) - 4;
                var r = 29 + noise;
                var g = 40 + noise;
                var b = 49 + noise;
                var border = x < 3 || y < 3 || x > 252 || y > 252;
                var inset = x == 9 || x == 246 || y == 9 || y == 246;
                var seam = (x == 127 || x == 128 || y == 127 || y == 128);
                if (border) { r = 48; g = 66; b = 77; }
                else if (inset) { r = 40; g = 55; b = 65; }
                else if (seam) { r = 32; g = 46; b = 56; }
                var bolt = (x == 19 || x == 236) && (y == 19 || y == 236);
                if (bolt) { r = 67; g = 98; b = 105; }
                pixels[y * 256 + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
            }
        }
        var texture = new Texture2D(256, 256, TextureFormat.RGBA32, true);
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Mesh CreateRingMesh(string name, float inner, float outer, int segments)
    {
        var path = AssetRoot + "/Meshes/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.name = name;
        var vertices = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[segments * 6];
        for (var i = 0; i <= segments; i++)
        {
            var angle = i * Mathf.PI * 2f / segments;
            var sin = Mathf.Sin(angle);
            var cos = Mathf.Cos(angle);
            vertices[2 * i] = new Vector3(sin * inner, 0, cos * inner);
            vertices[2 * i + 1] = new Vector3(sin * outer, 0, cos * outer);
            uv[2 * i] = new Vector2(i / (float)segments, 0);
            uv[2 * i + 1] = new Vector2(i / (float)segments, 1);
            if (i == segments) continue;
            var t = i * 6;
            var v = i * 2;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v + 1;
            triangles[t + 4] = v + 3;
            triangles[t + 5] = v + 2;
        }
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void ConfigurePreviewCameraAndLight()
    {
        var camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(0, 76, -58);
            camera.transform.rotation = Quaternion.LookRotation(-camera.transform.position, Vector3.up);
            camera.orthographic = true;
            camera.orthographicSize = 38f;
            camera.backgroundColor = new Color(0.035f, 0.055f, 0.075f);
            camera.clearFlags = CameraClearFlags.SolidColor;
        }
        var light = Object.FindObjectOfType<Light>();
        if (light != null && light.type == LightType.Directional)
        {
            light.transform.rotation = Quaternion.Euler(55f, -35f, 0);
            light.color = new Color(0.77f, 0.85f, 1f);
            light.intensity = 1.15f;
        }
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.26f, 0.32f, 0.38f);
    }
}
#endif
