using System.Collections.Generic;
using UnityEngine;

// 机械弩:攻击范围 = 自身行左右各1格 + 面朝方向前方3×3
// 形状(朝 +X / Y=0 时):
//
//     ┌───┬───┬───┐
//     │ ■ │ ■ │ ■ │  dx=3
//     ├───┼───┼───┤
//     │ ■ │ ■ │ ■ │  dx=2
//     ├───┼───┼───┤
//     │ ■ │ ■ │ ■ │  dx=1
//     └───┴───┴───┘
//     │ 左 │ 自 │ 右 │  dx=0
//    dy=+1   0   -1
//
// 塔旋转时整个形状跟着旋转(4 个方向)
public class Mechanical_crossbow : Tower
{
    // 朝 +X 方向时的相对偏移(dx=gridX偏移, dy=gridY偏移)
    // +X 时: 前方=+X(dx增大), 左=+Z(dy增大), 右=-Z(dy减小)
    static readonly Vector2Int[] baseOffsets = new Vector2Int[]
    {
        // 自身行:左(+Z) / 自身 / 右(-Z)
        new Vector2Int(0, 1),
        new Vector2Int(0, 0),
        new Vector2Int(0, -1),
        // 前方 3×3(dx=1~3, dy=-1~1)
        new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(1, -1),
        new Vector2Int(2, 1), new Vector2Int(2, 0), new Vector2Int(2, -1),
        new Vector2Int(3, 1), new Vector2Int(3, 0), new Vector2Int(3, -1),
    };

    // override基类:返回机械弩特有的攻击范围
    public override List<Vector2Int> GetAttackRangeTiles()
    {
        List<Vector2Int> result = new List<Vector2Int>();
        if (currentTile == null) return result;

        int facing = GetFacingIndex();
        int baseX = currentTile.gridX;
        int baseY = currentTile.gridY;

        foreach (var offset in baseOffsets)
        {
            Vector2Int rotated = RotateOffset(offset, facing);
            result.Add(new Vector2Int(baseX + rotated.x, baseY + rotated.y));
        }
        return result;
    }

    // === 攻击逻辑 ===

    private float attackTimer;
    private Enemy currentTarget;  // 当前正在瞄准/攻击的敌人

    void Update()
    {
        if (currentTile == null || towerType == null) return;
        if (!isConfirmed) return;   // 玩家尚未确认方向:既不瞄准也不攻击

        // 锁定目标:当前目标失效(死亡/离开范围)才换新目标
        // 避免反复切换目标导致前一个没打死就换下一个
        if (currentTarget != null && !IsTargetInAttackRange(currentTarget))
            currentTarget = null;
        if (currentTarget == null)
            currentTarget = FindTargetInAttackRange();

        // 视觉瞄准:让塔整体朝向敌人(前方+X 朝敌人,仅动 Y 轴)
        // 注意:不动 facingIndex,所以攻击范围仍保持玩家设定的方向不变
        if (currentTarget != null)
        {
            Vector3 dir = currentTarget.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                // 塔的前方是+X,计算让+X 朝敌人的 Y 旋转角
                float angle = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                // 保留预制体的 baseRot(如 X=-90 立起模型),只覆盖 Y 旋转
                Quaternion baseRot = towerType.towerPrefab != null ? towerType.towerPrefab.transform.rotation : Quaternion.identity;
                transform.rotation = Quaternion.Euler(0f, angle, 0f) * baseRot;
            }
        }

        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0f)
        {
            if (currentTarget != null)
            {
                GetComponent<OperatorView>()?.Shot(currentTarget);
                currentTarget.TakeDamage(towerType.towerDamage);
                Debug.Log($"[Mechanical_crossbow] 攻击敌人,造成 {towerType.towerDamage} 伤害");
                attackTimer = towerType.towerAttackSpeed > 0 ? 1f / towerType.towerAttackSpeed : 1f;
            }
        }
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

    // 检查目标是否仍在攻击范围内(死亡时 Enemy 会被 Destroy,currentTarget==null 即失效)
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

    // Scene 视图里可视化攻击范围(只有选中时显示)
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
