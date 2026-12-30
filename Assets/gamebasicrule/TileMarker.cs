using UnityEngine;

// 美术摆的格子预制体上挂这个组件,标记它是哪种 TileMap 类型。
// GridMap.ScanFromScene() 在 Awake 时扫描所有 TileMarker,
// 根据其世界位置反算 gridX/gridY,自动填充 tiles 数组。
// 这样美术可以完全自由地在 Scene 里捏地图,程序数据层零维护。
public class TileMarker : MonoBehaviour
{
    public TileMap tileType = TileMap.Blocked;

    // 可选:该格子的 Y 高度偏移(相对 GridMap.origin.y)。
    // 高台位通常比地面高,美术可以自由抬高模型,这里只是记录"逻辑高度",
    // 用于将来放塔时把塔放到正确的高度。0 表示和 origin.y 一致。
    public float heightOffset = 0f;
}
