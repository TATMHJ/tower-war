using System.Collections.Generic;
using UnityEngine;

// 敌人生成器:在出生点生成敌人预制体(暂不包含寻路)
public class EnemySpawner : MonoBehaviour
{
    public GridMap gridMap;
    public EnemyDatabase enemyDatabase;  // 拖入 EnemyDatabase.asset

    [Header("生成高度")]
    [Tooltip("所有敌人通用的 Y 偏移。最终 Y = origin.y + 该值 + 每种敌人自己的 Spawn Height Offset(在 EnemyDatabase 里配)")]
    public float spawnHeightOffset = 1f;

    private List<SpawnPoint> spawnPoints;

    void Start()
    {
        if (gridMap == null)
            gridMap = FindObjectOfType<GridMap>();

        spawnPoints = gridMap.GetSpawnPoints();

        if (spawnPoints.Count == 0)
            Debug.LogWarning("[EnemySpawner] 没有出生点!请在 GridMap 涂 enemyhome 或配置 Spawn Points。");
        if (enemyDatabase == null)
            Debug.LogWarning("[EnemySpawner] 没有赋值 EnemyDatabase!");
    }
    void Update()
    {
       
    }

 

    // 在指定出生点生成指定敌人
    public void SpawnEnemyAt(int spawnIndex, int enemyIndex)
    {
        if (!CheckReady(enemyIndex)) return;
        if (spawnIndex < 0 || spawnIndex >= spawnPoints.Count) return;

        SpawnAt(spawnPoints[spawnIndex], enemyIndex);
    }

    bool CheckReady(int enemyIndex)
    {
        if (spawnPoints.Count == 0) return false;
        if (enemyDatabase == null || enemyDatabase.enemies == null) return false;
        if (enemyIndex < 0 || enemyIndex >= enemyDatabase.enemies.Length) return false;
        return true;
    }

    void SpawnAt(SpawnPoint sp, int enemyIndex)
    {
        EnemyTypeData data = enemyDatabase.enemies[enemyIndex];
        if (data.enemyPrefab == null)
        {
            Debug.LogError($"[EnemySpawner] 敌人 [{enemyIndex}] 没有预制体!");
            return;
        }

        // 选一个目标点
        List<MapTile> targets = gridMap.FindEnemyTargets();
        if (targets.Count == 0)
        {
            Debug.LogError("[EnemySpawner] 没有 enemytarget,无法寻路!");
            return;
        }
        MapTile target = targets[Random.Range(0, targets.Count)];

        // 算路径
        bool isFly = data.enemyType == EnemyType.fly;
        System.Func<int, int, bool> walkable = isFly
            ? gridMap.IsWalkableForFly
            : gridMap.IsWalkableForGround;

        List<Vector2Int> path = Astar.FindPath(gridMap, sp.gridX, sp.gridY, target.gridX, target.gridY, walkable);
        if (path == null)
        {
            Debug.LogError($"[EnemySpawner] 从 ({sp.gridX},{sp.gridY}) 到 ({target.gridX},{target.gridY}) 无路径!");
            return;
        }

        // 生成敌人(初始 Y = origin.y + Spawner全局偏移 + 该敌人专属偏移)
        Vector3 pos = gridMap.GridToWorld(sp.gridX, sp.gridY);
        pos.y = gridMap.origin.y + spawnHeightOffset + data.spawnHeightOffset;

        // 初始旋转 = 配置的 offset(如立起修正) × 预制体自带旋转
        Quaternion spawnRot = Quaternion.Euler(data.spawnRotationOffset) * data.enemyPrefab.transform.rotation;
        GameObject enemyObj = Instantiate(data.enemyPrefab, pos, spawnRot);
        Enemy enemy = enemyObj.GetComponent<Enemy>();
        
        
        if (enemy != null)
        {
            enemy.enemyData = data;
            enemy.Init();              // 初始化血量
            enemy.SetPath(path, gridMap);
        }
        else
        {
            Debug.LogError($"[EnemySpawner] 预制体 {data.enemyPrefab.name} 上没有 Enemy 脚本!敌人无法移动。");
        }

        Debug.Log($"[EnemySpawner] 在 ({sp.gridX},{sp.gridY}) 生成 {data.enemyType} 敌人,路径长度 {path.Count}");
    }
}
