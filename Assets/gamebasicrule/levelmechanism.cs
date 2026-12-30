using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ========== 可序列化配置结构(Inspector 内可直接编辑) ==========

// 单次出兵条目:在指定时间,从指定出生点,出指定敌人
[System.Serializable]
public class SpawnEntry
{
    [Tooltip("相对波次开始的出兵时间(秒)")]
    public float spawnTime = 0f;

    [Tooltip("出生点索引,对应 GridMap.SpawnPoints 列表的下标;负数=随机选一个可用出生点")]
    public int spawnPointIndex = 0;

    [Tooltip("敌人名称,必须与 EnemyDatabase 中某个 enemyName 完全一致")]
    public string enemyName = "";

    [Tooltip("同一种敌人连续出兵数量(>1时按 spawnInterval 间隔出兵)")]
    public int count = 1;

    [Tooltip("连续出兵时,每个敌人之间的间隔(秒)")]
    public float spawnInterval = 0.5f;

    [Tooltip("运行时缓存:根据 enemyName 查得的 EnemyDatabase 下标,未解析为 -1")]
    [System.NonSerialized] public int resolvedEnemyIndex = -1;
}

// 一个波次:包含多个出兵条目,波次之间有间隔
[System.Serializable]
public class Wave
{
    [Tooltip("波次名称(仅用于 Inspector 标识)")]
    public string waveName = "Wave";

    [Tooltip("波次开始前的延迟(从上一波结束开始算,第一波从关卡开始算)")]
    public float delayBeforeWave = 5f;

    [Tooltip("本波的出兵条目列表,每个条目按 spawnTime 顺序依次出兵")]
    public SpawnEntry[] spawns = new SpawnEntry[0];
}

// ========== 关卡机制控制器 ==========
// 功能:
//  1. 获取场景敌人出生点(ReadSpawnPoints / 运行时 Debug 显示)
//  2. 编辑波次配置(Wave/SpawnEntry:出兵时间/出生点/敌人种类/数量)
//  3. 按配置自动调度出兵(StartLevel 启动)
// 注:类名与文件名 levelmechanism.cs 完全一致,Unity 才能挂载为组件
public class levelmechanism : MonoBehaviour
{
    public static levelmechanism Instance;

    [Header("引用")]
    public GridMap gridMap;
    public EnemySpawner enemySpawner;
    public EnemyDatabase enemyDatabase;

    [Header("关卡波次配置")]
    [Tooltip("第 0 波最早开始,依次进行;全部完成后进入空闲状态")]
    public Wave[] waves = new Wave[0];

    [Header("运行时状态")]
    public bool autoStartOnAwake = true;     // 启动自动开始(方便测试)
    public bool isRunning = false;           // 关卡是否在运行中
    public int currentWaveIndex = -1;        // 当前波次下标(-1=未开始)

    // 运行时调度
    /// <summary>关卡启动后经过的总秒数(只读,暂停时不动)</summary>
    public float levelTimer { get; private set; }   // 从关卡开始经过的秒数
    private Coroutine levelCoroutine;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        if (gridMap == null) gridMap = FindObjectOfType<GridMap>();
        if (enemySpawner == null) enemySpawner = FindObjectOfType<EnemySpawner>();
        if (enemyDatabase == null && enemySpawner != null)
            enemyDatabase = enemySpawner.enemyDatabase;

        // 打印当前可用出生点(需求 1:获取场景敌人出生点)
        LogSpawnPoints();

        // 解析敌人名称 -> 数据库下标
        ResolveAllEnemyNames();

        if (autoStartOnAwake) StartLevel();
    }

    // =========================================================
    // 功能 1:获取场景敌人出生点
    // =========================================================

    /// <summary>
    /// 读取当前场景所有敌人出生点(优先用 GridMap.Inspector 配置,否则扫描 enemyhome)
    /// 返回列表按配置顺序排列,每个元素含名称 + gridX/gridY + 世界坐标。
    /// </summary>
    public List<SpawnPoint> ReadSpawnPoints()
    {
        if (gridMap == null) return new List<SpawnPoint>();
        return gridMap.GetSpawnPoints();
    }

    /// <summary>
    /// 按名字查找出生点,找不到返回 null
    /// </summary>
    public SpawnPoint FindSpawnPointByName(string name)
    {
        foreach (var sp in ReadSpawnPoints())
            if (sp.name == name) return sp;
        return null;
    }

    /// <summary>
    /// 返回出生点总数
    /// </summary>
    public int SpawnPointCount => ReadSpawnPoints().Count;

    // Debug 打印出生点信息(启动时调用)
    void LogSpawnPoints()
    {
        var list = ReadSpawnPoints();
        Debug.Log($"[LevelMechanism] 场景可用出生点数量: {list.Count}");
        for (int i = 0; i < list.Count; i++)
        {
            var sp = list[i];
            Vector3 world = gridMap != null ? gridMap.GridToWorld(sp.gridX, sp.gridY) : Vector3.zero;
            Debug.Log($"  [{i}] {sp.name}  格子=({sp.gridX},{sp.gridY})  世界=({world.x:F1},{world.z:F1})");
        }
    }

    // =========================================================
    // 功能 2:解析配置 -> 数据库索引
    // =========================================================

    // 根据 enemyName 查 EnemyDatabase.enemies 下标
    public int GetEnemyIndexByName(string enemyName)
    {
        if (enemyDatabase == null || enemyDatabase.enemies == null) return -1;
        if (string.IsNullOrEmpty(enemyName)) return -1;
        for (int i = 0; i < enemyDatabase.enemies.Length; i++)
        {
            if (enemyDatabase.enemies[i].enemyName == enemyName)
                return i;
        }
        return -1;
    }

    // 把所有 Wave/Entry 里写的 enemyName 解析成 resolvedEnemyIndex
    // 运行一次就好,Awake/Start 中调用
    void ResolveAllEnemyNames()
    {
        if (waves == null) return;
        int total = 0, failed = 0;
        foreach (var wave in waves)
        {
            if (wave.spawns == null) continue;
            foreach (var entry in wave.spawns)
            {
                total++;
                entry.resolvedEnemyIndex = GetEnemyIndexByName(entry.enemyName);
                if (entry.resolvedEnemyIndex < 0)
                {
                    failed++;
                    Debug.LogWarning($"[LevelMechanism] 波次[{wave.waveName}] 敌人名 '{entry.enemyName}' 在 EnemyDatabase 中找不到!");
                }
            }
        }
        if (total > 0)
            Debug.Log($"[LevelMechanism] 解析完成:共 {total} 条出兵配置,失败 {failed} 条。");
    }

    // =========================================================
    // 功能 2+3:关卡控制 + 出兵调度
    // =========================================================

    /// <summary>
    /// 启动关卡(从第 0 波开始按配置依次执行)
    /// </summary>
    public void StartLevel()
    {
        if (waves == null || waves.Length == 0)
        {
            Debug.LogWarning("[LevelMechanism] 没有配置任何波次,无法启动。");
            return;
        }
        if (isRunning)
        {
            Debug.LogWarning("[LevelMechanism] 关卡已经在运行中。");
            return;
        }

        // 重新解析一次(运行期间 EnemyDatabase 可能变)
        ResolveAllEnemyNames();

        isRunning = true;
        levelTimer = 0f;
        currentWaveIndex = -1;
        if (levelCoroutine != null) StopCoroutine(levelCoroutine);
        levelCoroutine = StartCoroutine(RunWaves());
        Debug.Log("[LevelMechanism] ========== 关卡开始 ==========");
    }

    /// <summary>
    /// 暂停关卡(暂停定时器,不销毁已出兵)
    /// </summary>
    public void PauseLevel() { isRunning = false; }

    /// <summary>
    /// 从暂停处继续关卡
    /// </summary>
    public void ResumeLevel() { isRunning = true; }

    /// <summary>
    /// 停止关卡(中断所有待出兵)
    /// </summary>
    public void StopLevel()
    {
        isRunning = false;
        if (levelCoroutine != null) StopCoroutine(levelCoroutine);
        levelCoroutine = null;
        Debug.Log("[LevelMechanism] ========== 关卡已停止 ==========");
    }

    // 波次主循环协程
    IEnumerator RunWaves()
    {
        for (int w = 0; w < waves.Length; w++)
        {
            currentWaveIndex = w;
            Wave wave = waves[w];

            // 波次延迟(第 1 波 delayBeforeWave 从关卡开始算,后续从上一波结束算)
            Debug.Log($"[LevelMechanism] ------ 等待 {wave.delayBeforeWave:F1}s 后开始波次 {w} [{wave.waveName}] ------");
            float t = 0;
            while (t < wave.delayBeforeWave)
            {
                while (!isRunning) yield return null;   // 暂停等待
                float dt = Time.deltaTime;
                t += dt;
                levelTimer += dt;                       // 同步递增全局关卡时间
                yield return null;
            }

            Debug.Log($"[LevelMechanism] ===== 波次 {w} [{wave.waveName}] 开始 =====");

            // 计算本波条目按 spawnTime 排序的执行队列
            List<SpawnEntry> sorted = new List<SpawnEntry>(wave.spawns ?? new SpawnEntry[0]);
            sorted.Sort((a, b) => a.spawnTime.CompareTo(b.spawnTime));

            // 对每个 SpawnEntry,到 spawnTime 时触发 SpawnEntryN 次
            float waveTime = 0f;
            int cursor = 0;          // 下一条要触发的 entry 下标
            var runningEntries = new List<IEnumerator>();  // 同一条目连续出兵的协程

            while (cursor < sorted.Count || runningEntries.Count > 0)
            {
                while (!isRunning) yield return null;       // 暂停

                float dt = Time.deltaTime;
                waveTime += dt;
                levelTimer += dt;                           // 同步递增全局关卡时间

                // 触发到达时间的条目(可能一次过几条)
                while (cursor < sorted.Count && sorted[cursor].spawnTime <= waveTime)
                {
                    var e = sorted[cursor];
                    runningEntries.Add(RunEntry(e));
                    cursor++;
                }

                // 推进所有"连续出兵"协程一步
                for (int i = runningEntries.Count - 1; i >= 0; i--)
                {
                    if (!runningEntries[i].MoveNext())
                        runningEntries.RemoveAt(i);
                }

                yield return null;
            }

            Debug.Log($"[LevelMechanism] ===== 波次 {w} [{wave.waveName}] 完成 ===== 用时 {waveTime:F1}s");
        }

        currentWaveIndex = waves.Length;
        isRunning = false;
        Debug.Log("[LevelMechanism] ========== 所有波次完成,关卡结束 ==========");
    }

    // 单个 SpawnEntry 的"连续出兵"迭代器(MoveNext 一次推进一小步出 1 个兵)
    IEnumerator RunEntry(SpawnEntry entry)
    {
        int total = Mathf.Max(1, entry.count);
        for (int i = 0; i < total; i++)
        {
            SpawnOne(entry);
            if (i < total - 1)
            {
                // 等待 spawnInterval 秒(按帧切片)
                float t = 0;
                while (t < entry.spawnInterval)
                {
                    while (!isRunning) yield return null;
                    t += Time.deltaTime;
                    yield return null;
                }
            }
        }
    }

    // 实际生成一个敌人(调用 EnemySpawner)
    void SpawnOne(SpawnEntry entry)
    {
        if (entry.resolvedEnemyIndex < 0)
        {
            Debug.LogWarning($"[LevelMechanism] 跳过未解析的出兵条目(enemyName={entry.enemyName})。");
            return;
        }
        if (enemySpawner == null) return;

        var points = ReadSpawnPoints();
        if (points.Count == 0) return;

        int spawnIdx;
        if (entry.spawnPointIndex >= 0 && entry.spawnPointIndex < points.Count)
            spawnIdx = entry.spawnPointIndex;
        else
            spawnIdx = Random.Range(0, points.Count);  // 负数=随机

        enemySpawner.SpawnEnemyAt(spawnIdx, entry.resolvedEnemyIndex);
    }

    // =========================================================
    // 手动接口(方便测试/外部脚本调用)
    // =========================================================

    /// <summary>
    /// 立刻从指定出生点出指定敌人(不依赖波次配置)
    /// </summary>
    public void ManualSpawn(int spawnPointIndex, string enemyName)
    {
        int idx = GetEnemyIndexByName(enemyName);
        if (idx < 0) { Debug.LogWarning($"[LevelMechanism] 敌人名 {enemyName} 找不到。"); return; }
        if (enemySpawner == null) { Debug.LogWarning("[LevelMechanism] EnemySpawner 为空。"); return; }
        enemySpawner.SpawnEnemyAt(spawnPointIndex, idx);
    }

    /// <summary>
    /// 从指定出生点出 N 个指定敌人,间隔 interval 秒
    /// </summary>
    public void ManualSpawnBurst(int spawnPointIndex, string enemyName, int count, float interval)
    {
        StartCoroutine(RunEntry(new SpawnEntry
        {
            spawnPointIndex = spawnPointIndex,
            enemyName = enemyName,
            resolvedEnemyIndex = GetEnemyIndexByName(enemyName),
            count = count,
            spawnInterval = interval
        }));
    }
}
