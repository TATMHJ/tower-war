using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Ground_artillery : Tower

{
    static readonly Vector2Int[] baseOffsets = new Vector2Int[]
    {
        //正前方五格包括自身
        new Vector2Int(1, 0),
        new Vector2Int(2, 0),
        new Vector2Int(3, 0),
        new Vector2Int(4, 0),
        new Vector2Int(5, 0),
        new Vector2Int(0, 0),
    };
    //override，返回所有可攻击的网格坐标
    public override List<Vector2Int> GetAttackRangeTiles()
    {
    List<Vector2Int>result = new List<Vector2Int>();
    if(currentTile == null)
    {
        return result;
    }
    int facing=GetFacingIndex();
    int basedX=currentTile.gridX;
    int basedY=currentTile.gridY;
    foreach(var offset in baseOffsets)
    {
        Vector2Int rotated=RotateOffset(offset,facing);
        result.Add(new Vector2Int(basedX+rotated.x,basedY+rotated.y));
    }
    return result;
}
    private float attackTimer;
    private Enemy currentTarget;

    [Header("炮弹")]
    [Tooltip("炮弹预制体(需带 Collider)。留空则退回瞬时范围伤害。")]
    public GameObject shellPrefab;
    [Tooltip("炮弹飞行速度(单位/秒)")]
    public float shellSpeed = 12f;
    [Tooltip("炮弹生成点相对塔位置的高度偏移")]
    public float shellSpawnHeight = 1.5f;

    void Update()
    {
        if (currentTile == null || towerType == null) return;
        if (!isConfirmed) return;
        // 锁定目标:当前目标失效(死亡/离开范围)才换新目标
        // 避免反复切换目标导致前一个没打死就换下一个
        if (currentTarget != null && !IsTargetInAttackRange(currentTarget))
            currentTarget = null;
        if (currentTarget == null)
            currentTarget = FindTargetInAttackRange();

        // 炮台不转向:保持玩家放置时确认的方向(攻击范围由 facingIndex 决定)
         attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            if (currentTarget != null)
            {
                Fire(currentTarget);
                attackTimer = towerType.towerAttackSpeed > 0 ? 1f / towerType.towerAttackSpeed : 1f;
            }
        }

    }

    // 开火:发射炮弹;没配炮弹预制体时退回瞬时范围伤害
    void Fire(Enemy targetEnemy)
    {
        if (shellPrefab != null)
        {
            GridMap gridMap = FindObjectOfType<GridMap>();
            float tileSize = gridMap != null ? gridMap.tileSize : 1f;

            Vector3 spawnPos = transform.position + Vector3.up * shellSpawnHeight;
            GameObject shellObj = Instantiate(shellPrefab, spawnPos, Quaternion.identity);
            ArtilleryShell shell = shellObj.GetComponent<ArtilleryShell>();
            if (shell == null) shell = shellObj.AddComponent<ArtilleryShell>();
            GetComponent<OperatorView>()?.Shot(targetEnemy, shell);

            shell.Launch(
                targetEnemy,
                towerType.towerDamage,
                shellSpeed,
                towerType.attackTargetType,
                tileSize
            );
            Debug.Log($"[Ground_artillery] 发射炮弹 → {targetEnemy.enemyData?.enemyName}");
        }
        else
        {
            // 无炮弹预制体:瞬时范围伤害兜底
            GetComponent<OperatorView>()?.Shot(targetEnemy);
            DealSplashDamage(targetEnemy);
        }
    }

    // 范围伤害:以目标所在格子为中心 3×3(半径1格),对其中所有可攻击敌人(地面)造成伤害
    void DealSplashDamage(Enemy centerEnemy)
    {
        GridMap gridMap = FindObjectOfType<GridMap>();
        if (gridMap == null || centerEnemy == null) return;

        if (!gridMap.WorldToGrid(centerEnemy.transform.position, out int cx, out int cy))
            return;

        Enemy[] allEnemies = FindObjectsOfType<Enemy>();
        int hitCount = 0;
        foreach (var enemy in allEnemies)
        {
            if (enemy == null) continue;
            // 只打塔允许攻击的类型(炮台配 GroundOnly → 飞行敌人不受伤)
            if (!CanAttackEnemy(enemy)) continue;

            if (gridMap.WorldToGrid(enemy.transform.position, out int ex, out int ey))
            {
                // 3×3:格子距离中心各方向不超过 1 格
                if (Mathf.Abs(ex - cx) <= 1 && Mathf.Abs(ey - cy) <= 1)
                {
                    enemy.TakeDamage(towerType.towerDamage);
                    hitCount++;
                }
            }
        }
        Debug.Log($"[Ground_artillery] 炮击格子({cx},{cy}),3×3 范围命中 {hitCount} 个地面敌人,各受 {towerType.towerDamage} 伤害");
    }

     // 在攻击范围内查找剩余路径最短的敌人(最接近终点,优先击杀)
    Enemy FindTargetInAttackRange()
    {
        GridMap gridMap = FindObjectOfType<GridMap>();
        if (gridMap == null) return null;

        List<Vector2Int> rangeTiles = GetAttackRangeTiles();
        Enemy[] allEnemies = FindObjectsOfType<Enemy>();

        Enemy best = null;
        int bestRemaining = int.MaxValue;

        foreach (var enemy in allEnemies)
        {
            if (enemy == null) continue;
            // 按塔的攻击类型过滤(只打地面/只打飞行/都打)
            if (!CanAttackEnemy(enemy)) continue;
            // 算敌人所在格子
            if (gridMap.WorldToGrid(enemy.transform.position, out int ex, out int ey))
            {
                bool inRange = false;
                foreach (var tile in rangeTiles)
                {
                    if (tile.x == ex && tile.y == ey)
                    {
                        inRange = true;
                        break;
                    }
                }
                if (inRange)
                {
                    int remaining = enemy.GetRemainingPathCount();
                    if (remaining < bestRemaining)
                    {
                        bestRemaining = remaining;
                        best = enemy;
                    }
                }
            }
        }
        return best;
    }
    bool IsTargetInAttackRange(Enemy target)
    {
        if (target == null) return false;
        // 目标类型不在塔的攻击范围内,视为无效
        if (!CanAttackEnemy(target)) return false;

        GridMap gridMap = FindObjectOfType<GridMap>();
        if (gridMap == null) return false;

        if (!gridMap.WorldToGrid(target.transform.position, out int ex, out int ey))
            return false;

        List<Vector2Int> rangeTiles = GetAttackRangeTiles();
        foreach (var tile in rangeTiles)
        {
            if (tile.x == ex && tile.y == ey)
                return true;
        }
        return false;
    }

     void OnDrawGizmosSelected()
    {
        if (currentTile == null) return;

        GridMap gridMap = FindObjectOfType<GridMap>();
        if (gridMap == null) return;

        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.4f);

        List<Vector2Int> tiles = GetAttackRangeTiles();
        foreach (var tile in tiles)
        {
            if (tile.x < 0 || tile.x >= gridMap.width || tile.y < 0 || tile.y >= gridMap.height)
                continue;  // 超出地图边界不画

            Vector3 center = gridMap.GridToWorld(tile.x, tile.y);
            center.y += 0.05f;  // 稍微抬高避免 Z-fighting
            Gizmos.DrawCube(center, new Vector3(gridMap.tileSize, 0.1f, gridMap.tileSize));
        }
    }
}
