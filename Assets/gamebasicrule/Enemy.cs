using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyType
{
    fly,
    ground
}

[System.Serializable]
public class EnemyTypeData
{
    public string enemyName;          // 敌人名称(唯一标识)
    public EnemyType enemyType;       // 地面/飞行
    public float enemySpeed;
    public int enemyDamage;
    public int enemyHealthMax;
    public int enemyHealthCurrent;   // 运行时初始血量,通常不用填

    public int enemyDefense;
    public float enemyAttackSpeed;
    public GameObject enemyPrefab;

    [Tooltip("该敌人专属生成高度偏移:最终 Y = origin.y + Spawner全局偏移 + 该值。\n用于补偿不同模型轴心不在底部/大小不同。\n悬空→调小;陷进地面→调大。")]
    public float spawnHeightOffset = 0f;

    [Tooltip("该敌人生成时的初始旋转(欧拉角,度)。\n用于修正模型导入朝向,如模型躺平填 ( -90, 0, 0 ) 立起。\n注意:Y 轴会被移动朝向逻辑覆盖,这里主要填 X/Z 修正。")]
    public Vector3 spawnRotationOffset = Vector3.zero;
}

[CreateAssetMenu(fileName = "EnemyDatabase", menuName = "Enemy/EnemyDatabase")]
public class EnemyDatabase : ScriptableObject
{
    public EnemyTypeData[] enemies;  // 所有敌人种类
}

public class Enemy : MonoBehaviour
{
    public EnemyTypeData enemyData;

    // 模型正前方(本地坐标)
    // 不同模型正向不同:Unity标准+Z=(0,0,1),+X=(1,0,0),-Z=(0,0,-1),-X=(-1,0,0)
    // 在 Inspector 里根据预制体实际朝向填写,运行时塔/敌人会让这个方向朝向目标
    [Header("模型正前方(本地坐标)")]
    [Tooltip("模型在预制体局部坐标系下的'正前方'方向。\n常见值:\n+Z (Unity标准) = (0,0,1)\n+X = (1,0,0)\n-Z = (0,0,-1)\n-X = (-1,0,0)")]
    public Vector3 localForward = new Vector3(0, 0, 1);

    // 实例级血量(每个敌人各自独立,不共享 EnemyTypeData 的数据)
    protected int currentHp;
    protected int maxHp;
    protected bool isDead = false;

    // 血条(代码生成,不依赖美术资源)
    protected GameObject healthBarBg;
    protected GameObject healthBarFg;

    // 寻路移动
    protected List<Vector2Int> path;
    protected int waypointIndex = 0;
    protected GridMap gridMap;
    internal GridMap MovementGrid => gridMap;
    internal Transform HealthBar => healthBarBg ? healthBarBg.transform : null;

    // 生成时的基础旋转(含 spawnRotationOffset,如 X=-90 立起)。
    // 朝向移动时只在它外面套一层 Y 旋转,保留 X/Z 的模型姿态修正。
    protected Quaternion baseRotation = Quaternion.identity;

    // 初始化血量(生成时由 EnemySpawner 调用)
    public virtual void Init()
    {
        // 记录生成时的基础旋转(此时 transform 已应用 spawnRotationOffset)
        baseRotation = transform.rotation;

        if (enemyData != null)
        {
            currentHp = enemyData.enemyHealthMax;
            maxHp = enemyData.enemyHealthMax;
            CreateHealthBar();
        }
    }

    // 受到伤害(先扣防御力,最低造成 1 点伤害)
    public virtual void TakeDamage(int dmg)
    {
        if (isDead) return;
        int defense = enemyData != null ? Mathf.Max(0, enemyData.enemyDefense) : 0;
        int actualDamage = Mathf.Max(1, dmg - defense);
        currentHp -= actualDamage;
        UpdateHealthBar();
        if (currentHp <= 0)
        {
            isDead = true;
            OnDeath();  // 子类可重写:分裂、爆炸等
        }
    }

    // 死亡钩子(子类重写实现特殊行为)
    protected virtual void OnDeath()
    {
        Destroy(gameObject);
    }

    // 到达终点钩子(子类重写:扣更多血、特殊效果等)
    protected virtual void OnReachEnd()
    {
        Debug.Log("[Enemy] 到达终点");
        life playerLife = FindObjectOfType<life>();
        if (playerLife != null)
        {
            playerLife.hp--;
            Debug.Log($"玩家生命减少至 {playerLife.hp}");
        }
        Destroy(gameObject);
    }

    // === 血条(代码生成,不依赖美术资源) ===

    void CreateHealthBar()
    {
        // 自适应头顶高度:用模型所有 Renderer 的世界包围盒顶部计算(兼容不同尺寸的模型)
        // 找不到 Renderer 时用兜底值 1.2
        float headOffset = 1.2f;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers != null && renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            // 世界顶部高度换算成本地 Y(除以根缩放),再加 0.3 余量让血条悬在头顶
            headOffset = (bounds.max.y - transform.position.y)
                         / Mathf.Max(0.01f, transform.lossyScale.y)
                         + 0.3f;
        }

        // 用引擎内置白色纹理生成方形 Sprite(PPU=1,原始大小=4x4 世界单位)
        Sprite whiteSquare = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0, 0, 4, 4),
            new Vector2(0.5f, 0.5f),
            1f
        );

        // 背景条(红色,固定大小) — 宽1.0 高0.16 世界单位
        GameObject bg = new GameObject("HealthBarBg");
        healthBarBg = bg;
        bg.transform.SetParent(transform);
        bg.transform.localPosition = new Vector3(0, headOffset, 0);  // 自动头顶
        bg.transform.localScale = new Vector3(0.5f, 0.04f, 1f);  // 宽2.0 高0.16
        SpriteRenderer bgRenderer = bg.AddComponent<SpriteRenderer>();
        bgRenderer.sprite = whiteSquare;
        bgRenderer.color = new Color(0.3f, 0f, 0f, 0.8f);
        bgRenderer.sortingOrder = 100;

        // 前景条(绿色,按血量缩放)
        healthBarFg = new GameObject("HealthBarFg");
        healthBarFg.transform.SetParent(bg.transform);
        healthBarFg.transform.localPosition = Vector3.zero;
        healthBarFg.transform.localScale = Vector3.one;
        SpriteRenderer fgRenderer = healthBarFg.AddComponent<SpriteRenderer>();
        fgRenderer.sprite = whiteSquare;  // 和 bg 用同一个 Sprite(中心 pivot)
        fgRenderer.color = Color.green;
        fgRenderer.sortingOrder = 101;
    }

    void UpdateHealthBar()
    {
        if (healthBarFg == null || maxHp <= 0) return;
        float ratio = Mathf.Clamp01((float)currentHp / maxHp);
        // 中心 pivot:缩放 x + 左移保持左边对齐
        // 偏移 = -(1 - ratio) * 2  (2 = Sprite原始宽度4 / 2)
        healthBarFg.transform.localScale = new Vector3(ratio, 1f, 1f);
        healthBarFg.transform.localPosition = new Vector3(-2f * (1f - ratio), 0f, 0f);
        if (ratio < 0.3f)
            healthBarFg.GetComponent<SpriteRenderer>().color = Color.red;
    }

    // 设置路径并启动移动
    public void SetPath(List<Vector2Int> path, GridMap gridMap)
    {
        this.path = path;
        this.gridMap = gridMap;
        waypointIndex = 0;

        if (path == null || path.Count == 0)
        {
            Debug.LogWarning($"[Enemy] 没有路径,停在原地");
            return;
        }
        Debug.Log($"[Enemy] 路径长度 {path.Count},开始移动");
    }

    // 剩余路径长度(剩余 waypoint 数,越小越接近终点)
    // 无路径时返回 int.MaxValue(最低优先级)
    public int GetRemainingPathCount()
    {
        if (path == null || path.Count == 0) return int.MaxValue;
        return path.Count - waypointIndex;
    }
    // 计算当前移动方向(单位向量,用于朝向调整)
    // localForward = 模型正前方在根物体本地坐标系下的轴;baseRotation = 生成时姿态修正(如 X=-90 立起)
    // 最终旋转 = 绕Y(angle) × baseRotation:既保留立起修正,又让正前方水平朝向移动方向
    public void towardNextWaypoint()
    {
        if (path == null || path.Count == 0 || gridMap == null) return;
        if (waypointIndex >= path.Count) return;

        Vector3 target = gridMap.GridToWorld(path[waypointIndex].x, path[waypointIndex].y);
        target.y = transform.position.y;

        Vector3 direction = (target - transform.position);
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

        // localForward 经基础旋转后,在世界中的方向;再投影到水平面
        Vector3 worldForward = baseRotation * localForward;
        Vector3 worldForwardH = new Vector3(worldForward.x, 0f, worldForward.z);
        if (worldForwardH.sqrMagnitude < 0.0001f)
        {
            // 该本地方向经过基础旋转后变成垂直(如模型 X=-90 立起时,本地 +Z 会朝天)。
            // 此时 localForward 应改填"立起后水平朝前"的本地轴(通常是 (0,1,0) 或 (0,-1,0))。
            Debug.LogWarning($"[Enemy] localForward={localForward} 经基础旋转后为垂直方向,无法朝向移动。若模型用 Spawn Rotation Offset 立起(如 X=-90),请把 Local Forward 改成立起后朝前的本地轴(如 (0,1,0)/(0,-1,0))。");
            return;
        }
        worldForwardH.Normalize();

        // 计算"基础姿态下的正前方"到移动方向的 Y 夹角,在基础旋转外套 Y 旋转
        float angle = Vector3.SignedAngle(worldForwardH, direction, Vector3.up);
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.up) * baseRotation;
    }

    void Update()
    {
        if (path == null || path.Count == 0 || gridMap == null) return;

        if (waypointIndex >= path.Count)
        {
            OnReachEnd();  // 子类可重写
            return;
        }

        Vector3 target = gridMap.GridToWorld(path[waypointIndex].x, path[waypointIndex].y);
        target.y = transform.position.y;  // 保持自身高度

        float speed = enemyData != null ? enemyData.enemySpeed : 1f;
        transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, target) < 0.01f)
        {
            transform.position = target;
            waypointIndex++;
        }
        towardNextWaypoint();  // 朝向下一个 waypoint

    }

    // 血条始终朝向相机(Billboard 效果)
    void LateUpdate()
    {
        if (healthBarBg == null) return;
        Camera cam = Camera.main;
        if (cam != null)
            healthBarBg.transform.rotation = cam.transform.rotation;
    }
        
}
