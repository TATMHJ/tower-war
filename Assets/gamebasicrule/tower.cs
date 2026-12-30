using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 塔的部署类型:决定塔能放在哪种格子上
public enum DeployType
{
    Ground,    // 地面干员:只能放在 GroundSlot
    Platform   // 高台干员:只能放在 PlatformSlot
}

// 塔可攻击的敌人类型
public enum AttackTargetType
{
    GroundOnly,  // 只打地面敌人
    FlyOnly,     // 只打飞行敌人
    All           // 都能打
}

// 单种塔的数据(可序列化类,作为 TowerDatabase 的数组元素)
// 不再是 ScriptableObject,数据集中存在 TowerDatabase.asset 里
[System.Serializable]
public class TowerType
{
    public string towerName;
    public int towerCost;
    public int towerRange;
    public int towerDamage;
    
    public int towerHealthMax;
    public int towerHealthCurrent;

    public float towerAttackSpeed;

    public GameObject towerPrefab;

    public DeployType deployType ;  // 部署类型:地面 or 高台

    [Tooltip("放置高度额外偏移:格子部署高度 + 该值 = 塔最终Y。\n用于补偿模型轴心不在底部/模型大小不同。\n模型悬空→调小;陷进地面→调大。")]
    public float deployHeightOffset = 0f;

    public AttackTargetType attackTargetType = AttackTargetType.All;  // 可攻击的敌人类型
}

// 塔数据库:一个 asset 文件存所有塔的种类数据
// Project 窗口右键 → Create → TowerDefense → TowerDatabase 创建
// Inspector 里在 towers 数组添加元素,每种塔填自己的数据
[CreateAssetMenu(fileName = "TowerDatabase", menuName = "TowerDefense/TowerDatabase")]
public class TowerDatabase : ScriptableObject
{
    public TowerType[] towers;  // 所有塔种类
}

public class Tower : MonoBehaviour
{
    public TowerType towerType;
    public MapTile currentTile;

    public int towerLevel;

    // Y 轴旋转角度(放置后由玩家调整)
    public float yRotation = 0f;

    // 攻击范围朝向索引(独立于 transform.rotation)
    // 这样塔身视觉可朝向敌人时,攻击范围仍保持玩家设定的方向不变
    protected int facingIndex = 0;

    /// <summary>
    /// 是否已确认放置(玩家点击确认方向后变 true)。
    /// 子类攻击 Update 必须检查此标记:未确认时禁止攻击/瞄准。
    /// </summary>
    public bool isConfirmed { get; private set; }

    public void PlaceTower(MapTile tile)
    {
        currentTile = tile;
        tile.placedTower = this;
        isConfirmed = false;  // 放置但未确认方向,先不允许攻击
    }

    /// <summary>
    /// 玩家确认方向后由 BuildManager 调用:允许塔开始攻击。
    /// </summary>
    public void Confirm()
    {
        isConfirmed = true;
    }

    // 旋转塔朝向(由放置后流程调用)
    public void SetYRotation(float angle)
    {
        yRotation = angle;
        // 同步更新 facingIndex(攻击范围用)
        int idx = Mathf.RoundToInt(angle / 90f) % 4;
        if (idx < 0) idx += 4;
        facingIndex = idx;

        if (towerType != null && towerType.towerPrefab != null)
        {
            Quaternion extraRot = Quaternion.Euler(0f, angle, 0f);
            Quaternion baseRot = towerType.towerPrefab.transform.rotation;
            transform.rotation = extraRot * baseRot;
        }
        else
        {
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }
    }

    // 获取攻击范围内的所有格子坐标(供子类 override)
    // 默认实现:以自身为中心,朝正前方 towerRange 格的矩形范围
    public virtual List<Vector2Int> GetAttackRangeTiles()
    {
        List<Vector2Int> result = new List<Vector2Int>();
        if (currentTile == null || towerType == null) return result;

        int facing = GetFacingIndex();
        int baseX = currentTile.gridX;
        int baseY = currentTile.gridY;
        int range = towerType.towerRange;

        // 默认:自身行 + 前方 range 格,左右各1格
        for (int dx = 0; dx < range; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector2Int rotated = RotateOffset(new Vector2Int(dx, dy), facing);
                result.Add(new Vector2Int(baseX + rotated.x, baseY + rotated.y));
            }
        }
        return result;
    }

    // 获取朝向索引(0=+X, 1=-Z, 2=-X, 3=+Z)
    // 注意:返回独立的 facingIndex,不读 transform.rotation
    // 这样塔身视觉朝向敌人时,攻击范围仍保持玩家设定的方向
    protected int GetFacingIndex()
    {
        return facingIndex;
    }

    // 旋转偏移(根据朝向)
    protected Vector2Int RotateOffset(Vector2Int offset, int facing)
    {
        switch (facing)
        {
            case 0:  return offset;
            case 1:  return new Vector2Int(-offset.y, -offset.x);
            case 2:  return new Vector2Int(-offset.x, -offset.y);
            case 3:  return new Vector2Int(offset.y, offset.x);
            default: return offset;
        }
    }

    /// <summary>
    /// 判断塔是否能攻击该敌人(按 attackTargetType 过滤地面/飞行)。
    /// 子类在 FindTargetInAttackRange / IsTargetInAttackRange 里调用。
    /// </summary>
    protected bool CanAttackEnemy(Enemy enemy)
    {
        if (enemy == null || enemy.enemyData == null || towerType == null)
            return false;

        switch (towerType.attackTargetType)
        {
            case AttackTargetType.GroundOnly:
                return enemy.enemyData.enemyType == EnemyType.ground;
            case AttackTargetType.FlyOnly:
                return enemy.enemyData.enemyType == EnemyType.fly;
            case AttackTargetType.All:
            default:
                return true;
        }
    }
}
