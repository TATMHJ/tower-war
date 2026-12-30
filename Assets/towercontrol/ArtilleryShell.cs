using UnityEngine;

// 炮弹:炮台发射的飞行物。
// 追踪目标敌人(目标死亡则飞向最后已知位置),撞到敌人或飞抵落点后爆炸,
// 以落点格子为中心 3×3 对允许的敌人类型(如只地面)造成范围伤害。
public class ArtilleryShell : MonoBehaviour
{
    private Enemy target;
    private Vector3 aimPoint;          // 目标存活时实时更新,死亡后保留最后位置
    private float speed = 12f;
    private int damage;
    private AttackTargetType targetType = AttackTargetType.All;
    private float tileSize = 1f;

    private bool exploded = false;
    private float lifeTimer = 5f;      // 兜底:5 秒未命中自动销毁

    // 配置所需组件:触发器 Collider + 运动学刚体(保证 OnTriggerEnter 能触发)
    void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) col = gameObject.AddComponent<SphereCollider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
    }

    // 由炮台在发射时调用
    public void Launch(Enemy targetEnemy, int dmg, float flySpeed, AttackTargetType allowedType, float gridTileSize)
    {
        target = targetEnemy;
        damage = dmg;
        speed = flySpeed;
        targetType = allowedType;
        tileSize = gridTileSize;
        aimPoint = target != null ? target.transform.position : transform.position + transform.forward;
    }

    void Update()
    {
        if (exploded) return;

        // 兜底超时销毁
        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 目标还活着就实时追踪;死了就沿最后已知位置飞
        if (target != null)
            aimPoint = target.transform.position;

        Vector3 to = aimPoint - transform.position;
        to.y = 0f;  // 炮弹保持发射高度平飞

        float step = speed * Time.deltaTime;
        Vector3 dir = to.sqrMagnitude > 0.0001f ? to.normalized : transform.forward;
        transform.position += dir * step;

        // 飞抵落点 → 爆炸(即使目标已死亡/离开,3×3 内其他敌人仍受伤)
        if (to.sqrMagnitude <= step * step)
            Explode();
    }

    // 撞到敌人 → 在碰撞位置爆炸
    void OnTriggerEnter(Collider other)
    {
        if (exploded) return;
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
            Explode();
    }

    // 爆炸:以当前位置所在格子为中心 3×3 范围伤害
    void Explode()
    {
        if (exploded) return;
        exploded = true;

        GridMap gridMap = FindObjectOfType<GridMap>();
        Vector3 impact = transform.position;
        if (gridMap) impact.y = gridMap.origin.y;
        if (Camera.main) impact += Camera.main.transform.up * (.22f * tileSize);
        CombatImpact.Show(impact, tileSize, true);
        if (gridMap != null && gridMap.WorldToGrid(transform.position, out int cx, out int cy))
        {
            Enemy[] allEnemies = FindObjectsOfType<Enemy>();
            int hitCount = 0;
            foreach (var enemy in allEnemies)
            {
                if (enemy == null) continue;
                if (!CanHit(enemy)) continue;

                if (gridMap.WorldToGrid(enemy.transform.position, out int ex, out int ey)
                    && Mathf.Abs(ex - cx) <= 1 && Mathf.Abs(ey - cy) <= 1)
                {
                    enemy.TakeDamage(damage);
                    hitCount++;
                }
            }
            Debug.Log($"[ArtilleryShell] 炮弹在格子({cx},{cy})爆炸,3×3 命中 {hitCount} 个敌人,各受 {damage} 伤害");
        }

        Destroy(gameObject);
    }

    bool CanHit(Enemy enemy)
    {
        if (enemy == null || enemy.enemyData == null) return false;
        switch (targetType)
        {
            case AttackTargetType.GroundOnly:
                return enemy.enemyData.enemyType == EnemyType.ground;
            case AttackTargetType.FlyOnly:
                return enemy.enemyData.enemyType == EnemyType.fly;
            default:
                return true;
        }
    }
}
