using UnityEngine;

// 只保存关卡数据，场景中的模型和运行时单位不进入关卡资产。
public sealed class GridLevel : ScriptableObject
{
    public int width, height;
    public float size;
    public Vector3 origin;
    public float groundHeight, platformHeight;
    [HideInInspector] public TileMap[] cells;
    public SpawnPoint[] entrances;
}
