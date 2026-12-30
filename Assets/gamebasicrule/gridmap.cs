using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GridMap : MonoBehaviour
{
    public int width = 10;          // 网格列数(X 方向,左右)
    public int height = 6;          // 网格行数(Z 方向,前后/远近)
    public float tileSize = 1f;     // 每格在世界里的边长
    public Vector3 origin = Vector3.zero;  // 网格 (0,0) 格最低点对应的世界坐标,Y 分量决定整张地图高度

    [Header("Deploy Heights")]
    [Tooltip("地面位(GroundSlot)上放塔时,塔的 Y 坐标(世界空间,原点高度的绝对偏移)")]
    public float groundSlotHeight = 1f;
    [Tooltip("高台位(PlatformSlot)上放塔时,塔的 Y 坐标(世界空间,原点高度的绝对偏移)")]
    public float platformSlotHeight = 2.5f;

    [Header("Scene Scan")]
    [Tooltip("开启后 Awake 时扫描场景里所有 TileMarker 自动填充 tiles,覆盖默认 Initialize。用于美术手捏预制体的工作流。不用预制体时保持关闭即可。")]
    public bool scanFromSceneOnAwake = false;

    [Header("Spawn Points")]
    [Tooltip("出兵点列表,顺序即出兵顺序。留空则自动用地图上的 enemyhome 格子(无序)。")]
    [SerializeField]
    private List<SpawnPoint> spawnPoints = new List<SpawnPoint>();

    [SerializeField]
    private MapTile[] tiles;   // 一维数组,长度 = width * height,索引 = x * height + y

    void Awake()
    {
        Initialize();
        if (scanFromSceneOnAwake) ScanFromScene();
    }

    // 初始化一维数组,所有格子默认 Blocked。
    // 注意:如果 tiles 已存在且尺寸匹配(Editor 涂色已写入数据),会保留不动,不会被覆盖。
    // 如果尺寸改了,会重建数组(原数据丢失)。
    public void Initialize()
    {
        int expected = width * height;
        if (tiles != null && tiles.Length == expected)
            return;  // 已有数据,保留

        tiles = new MapTile[expected];
        for (int i = 0; i < expected; i++)
        {
            int x = i / height;
            int y = i % height;
            tiles[i] = new MapTile
            {
                gridX = x,
                gridY = y,
                tileType = TileMap.Blocked
            };
        }
    }

    // 坐标是否在地图范围内
    public bool InBounds(int x, int y)
    {
        return x >= 0 && x < width && y >= 0 && y < height;
    }

    // 取某格,越界返回 null
    public MapTile GetTile(int x, int y)
    {
        if (!InBounds(x, y)) return null;
        return tiles[x * height + y];
    }

    // 网格坐标 → 世界坐标(返回格子中心点,Y 分量保留 origin.y,基础坐标)
    public Vector3 GridToWorld(int x, int y)
    {
        return origin + new Vector3(
            x * tileSize+tileSize*0.5f,
            0f,
            y * tileSize +tileSize*0.5f 
        );
    }

    // 根据格子类型返回塔放置时的 Y 高度(世界坐标,相对于 origin.y 的绝对高度)
    // GroundSlot → origin.y + groundSlotHeight, PlatformSlot → origin.y + platformSlotHeight
    public float GetDeployHeight(TileMap tileType)
    {
        switch (tileType)
        {
            case TileMap.PlatformSlot: return origin.y + platformSlotHeight;
            case TileMap.GroundSlot:   return origin.y + groundSlotHeight;
            default:                    return origin.y;  // Road/Blocked 不会放塔,兜底值
        }
    }

    // 世界坐标 → 网格坐标,out 参数返回格子索引,返回值表示是否落在地图内
    public bool WorldToGrid(Vector3 worldPos, out int x, out int y)
    {
        Vector3 local = worldPos - origin;
        x = Mathf.FloorToInt(local.x / tileSize);
        y = Mathf.FloorToInt(local.z / tileSize);
        return InBounds(x, y);
    }

    // 该格是否可放置指定部署类型的干员
    // 规则:Ground 塔只能放 GroundSlot,Platform 塔只能放 PlatformSlot,且当前没塔
    public bool CanDeploy(int x, int y, DeployType deployType)
    {
        MapTile t = GetTile(x, y);
        if (t == null || t.placedTower != null) return false;

        if (deployType == DeployType.Ground)
            return t.tileType == TileMap.GroundSlot;
        else  // Platform
            return t.tileType == TileMap.PlatformSlot;
    }

    // 重载:不指定塔类型,只检查格子本身是否可部署(供编辑器/Gizmos 用)
    public bool CanDeploy(int x, int y)
    {
        MapTile t = GetTile(x, y);
        if (t == null || t.placedTower != null) return false;
        return t.tileType == TileMap.GroundSlot
            || t.tileType == TileMap.PlatformSlot;
    }

    // 查找所有敌人出生点(enemyhome),没有则返回空列表
    public List<MapTile> FindEnemyHomes()
    {
        List<MapTile> result = new List<MapTile>();
        if (tiles == null) return result;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (tiles[x * height + y].tileType == TileMap.enemyhome)
                    result.Add(tiles[x * height + y]);
        return result;
    }

    // 查找所有玩家保护点(enemytarget),没有则返回空列表
    public List<MapTile> FindEnemyTargets()
    {
        List<MapTile> result = new List<MapTile>();
        if (tiles == null) return result;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (tiles[x * height + y].tileType == TileMap.enemytarget)
                    result.Add(tiles[x * height + y]);
        return result;
    }

    // 地面敌人可走规则(阻挡数机制:暂不含塔阻挡,塔不影响寻路)
    public bool IsWalkableForGround(int x, int y)
    {
        MapTile t = GetTile(x, y);
        if (t == null) return false;
        return t.tileType == TileMap.Road
            || t.tileType == TileMap.GroundSlot
            || t.tileType == TileMap.enemyhome
            || t.tileType == TileMap.enemytarget;
    }

    // 飞行敌人可走规则:所有非 Blocked
    public bool IsWalkableForFly(int x, int y)
    {
        MapTile t = GetTile(x, y);
        if (t == null) return false;
        return t.tileType != TileMap.Blocked;
    }

    // 获取出兵点列表:
    // - 如果 Inspector 配了 spawnPoints,返回它(有序,用户控制顺序)
    // - 如果没配,从地图上的 enemyhome 格子自动扫描(无序兜底)
    public List<SpawnPoint> GetSpawnPoints()
    {
        if (spawnPoints != null && spawnPoints.Count > 0)
            return spawnPoints;
        // 兜底:从 tiles 扫描 enemyhome
        List<SpawnPoint> fallback = new List<SpawnPoint>();
        List<MapTile> homes = FindEnemyHomes();
        foreach (var tile in homes)
        {
            fallback.Add(new SpawnPoint { name = "Home", gridX = tile.gridX, gridY = tile.gridY });
        }
        return fallback;
    }

    // 把地图上所有 enemyhome 格子导入到 spawnPoints 列表(覆盖原有配置)
    // 供 Editor 按钮调用,方便快速初始化列表再手动调整顺序
    public void ImportSpawnPointsFromMap()
    {
        EnsureInitialized();
        spawnPoints = new List<SpawnPoint>();
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                MapTile t = GetTile(x, y);
                if (t != null && t.tileType == TileMap.enemyhome)
                {
                    spawnPoints.Add(new SpawnPoint { name = $"Home({x},{y})", gridX = x, gridY = y });
                }
            }
        }
    }

    // ===== 以下方法主要供 Editor 脚本使用 =====

    // tiles 是否已初始化
    public bool IsInitialized => tiles != null && tiles.Length == width * height;

    // 保留波次引用的入口顺序和名称，移除失效入口，并追加新入口。
    public void SyncEntrances(IEnumerable<SpawnPoint> preferred = null)
    {
        var result = new List<SpawnPoint>();
        var used = new HashSet<Vector2Int>();
        foreach (var p in preferred ?? spawnPoints ?? new List<SpawnPoint>())
        {
            if (p == null || GetTile(p.gridX, p.gridY)?.tileType != TileMap.enemyhome ||
                !used.Add(new Vector2Int(p.gridX, p.gridY))) continue;
            result.Add(new SpawnPoint { name = p.name, gridX = p.gridX, gridY = p.gridY });
        }
        foreach (var t in FindEnemyHomes())
            if (used.Add(new Vector2Int(t.gridX, t.gridY)))
                result.Add(new SpawnPoint { name = $"入口({t.gridX},{t.gridY})", gridX = t.gridX, gridY = t.gridY });
        spawnPoints = result;
    }

    // 编辑器调用:确保 tiles 已初始化(Edit 模式下 Awake 不跑)
    public void EnsureInitialized()
    {
        if (tiles == null) Initialize();
    }

    // 设置某格的类型(编辑器绘制用)
    public void SetTileType(int x, int y, TileMap type)
    {
        MapTile t = GetTile(x, y);
        if (t != null) t.tileType = type;
    }

    // 全部清空为 Blocked
    public void ClearAll()
    {
        EnsureInitialized();
        for (int i = 0; i < tiles.Length; i++)
            tiles[i].tileType = TileMap.Blocked;
    }

    // 扫描场景里所有 TileMarker,根据世界位置反算 gridX/gridY,填充 tiles。
    // 美术工作流:在 Scene 里自由摆预制体(挂 TileMarker),运行时自动同步到 GridMap 数据层。
    // 调用前会先 ClearAll,所以未摆 TileMarker 的格子默认是 Blocked。
    public void ScanFromScene()
    {
        EnsureInitialized();
        ClearAll();

        TileMarker[] markers = FindObjectsOfType<TileMarker>();
        foreach (var marker in markers)
        {
            Vector3 pos = marker.transform.position;
            if (WorldToGrid(pos, out int x, out int y))
            {
                tiles[x * height + y].tileType = marker.tileType;
            }
            else
            {
                Debug.LogWarning($"[GridMap] TileMarker '{marker.name}' 位置 {pos} 落在地图范围外,被忽略。请确认 GridMap 的 origin/width/height 配置。");
            }
        }

        Debug.Log($"[GridMap] ScanFromScene 完成,扫描到 {markers.Length} 个 TileMarker。");
    }

    //网格可视化
    [Header("Gizmos")]
    public bool showGridGizmos = true;
    public float gizmosThickness = 0.05f;  // 格子在 Y 方向的厚度,方便在 2.5D 俯视看到

    // 选中 GridMap 物体时,在 Scene 窗口绘制网格。
    // 编辑器未运行时所有格按默认占位显示;Play 模式下按真实 tileType 上色。
    void OnDrawGizmosSelected()
    {
        if (!showGridGizmos) return;

        Vector3 size = new Vector3(tileSize, gizmosThickness, tileSize);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector3 center = GridToWorld(x, y);
                center.y = origin.y + gizmosThickness * 0.5f; // 底部对齐 origin.y 平面

                TileMap type = TileMap.Blocked;
                bool hasTower = false;
                if (tiles != null)
                {
                    MapTile t = GetTile(x, y);
                    if (t != null)
                    {
                        type = t.tileType;
                        hasTower = t.placedTower != null;
                    }
                }

                Gizmos.color = ColorForTile(type, hasTower);
                Gizmos.DrawCube(center, size);
                Gizmos.color = Color.Lerp(Gizmos.color, Color.black, 0.5f);
                Gizmos.DrawWireCube(center, size);
            }
        }
    }

    Color ColorForTile(TileMap type, bool hasTower)
    {
        if (hasTower) return new Color(0.3f, 0.3f, 0.3f, 0.6f); // 已放塔:深灰
        switch (type)
        {
            case TileMap.GroundSlot:   return new Color(0.3f, 0.8f, 0.3f, 0.45f); // 地面位:绿
            case TileMap.PlatformSlot: return new Color(0.3f, 0.5f, 1.0f, 0.45f); // 高台位:蓝
            case TileMap.Road:         return new Color(0.6f, 0.6f, 0.6f, 0.45f); // 路:灰
            default:                   return new Color(0.8f, 0.2f, 0.2f, 0.25f); // Blocked:淡红(几乎不显眼)
        }
    }

    // 测试点击:选中场景中物体后运行,点击地图打印格子坐标和类型
    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, new Vector3(0, origin.y, 0));
            if (plane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                if (WorldToGrid(hit, out int x, out int y))
                {
                    MapTile t = GetTile(x, y);
                    Debug.Log($"点击格子 ({x}, {y})  类型={t.tileType}  放塔={t.placedTower != null}");
                }
                else
                {
                    Debug.Log("点出地图外了");
                }
            }
        }
    }
    
}
