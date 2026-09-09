using UnityEditor;
using UnityEngine;

/// <summary>
/// 将发布配置资源作为热更新工具的固定入口。
/// </summary>
[CustomEditor(typeof(HotUpdatePublishProfile))]
public sealed class HotUpdatePublishProfileEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var headerRect = EditorGUILayout.GetControlRect(false, 52);
        EditorGUI.DrawRect(headerRect, new Color(0.08f, 0.13f, 0.20f, 1f));
        var titleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 17,
            normal = { textColor = new Color(0.82f, 0.93f, 1f, 1f) },
        };
        GUI.Label(new Rect(headerRect.x + 12, headerRect.y + 8, headerRect.width - 24, 22), "热更新发布配置", titleStyle);
        GUI.Label(new Rect(headerRect.x + 12, headerRect.y + 31, headerRect.width - 24, 18),
            "HybridCLR  ·  YooAsset  ·  本机 HTTP 资源服务器", EditorStyles.miniLabel);

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox("这里保存发布参数。点击下方按钮会以当前配置打开完整发布工具。", MessageType.Info);

        DrawDefaultInspector();

        EditorGUILayout.Space();
        var previousColor = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.21f, 0.72f, 0.43f, 1f);
        if (GUILayout.Button("打开热更新发布工具", GUILayout.Height(40)))
        {
            HotUpdatePublishWindow.Open((HotUpdatePublishProfile)target);
        }
        GUI.backgroundColor = previousColor;
    }
}
