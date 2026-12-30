using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(GridMap))]
public class GridMapEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var g = (GridMap)target;
        EditorGUILayout.LabelField($"地图  {g.width} × {g.height}    格长 {g.tileSize}");
        if (GUILayout.Button("打开地图绘制器", GUILayout.Height(30))) GridPainter.Open(g);
        EditorGUILayout.HelpBox("在绘制器中更改尺寸、原点和地块。入口的列表顺序对应波次中的出生点编号。", MessageType.Info);
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script", "width", "height", "tileSize", "origin", "tiles");
        serializedObject.ApplyModifiedProperties();
    }
}
