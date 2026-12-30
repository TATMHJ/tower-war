using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 建造管理器:挂在场景中任意一个 GameObject 上即可。
// 工作流: 按住 UI 图标 → Ghost 出现并跟随鼠标 → 松开左键尝试放置 → 右键/ESC 取消
public class BuildManager : MonoBehaviour
{
    public static BuildManager Instance;

    [Header("引用")]
    public GridMap gridMap;          // 拖入场景里的 GridMap 物体
    public Material ghostMaterial;   // 半透明材质(Ghost 用),需在 Inspector 赋值或留空用默认

    [Header("状态")]
    public TowerType draggingTowerType;  // 当前正在拖的塔种类
    private GameObject ghostInstance;    // Ghost 虚影实例
    private bool isDragging = false;
    private float currentYRotation = 0f;  // 当前塔朝向(Y 轴旋转,90°一档)

    // 放置后旋转模式:塔已放置,鼠标控制其朝向
    private Tower pendingRotateTower;   // 等待旋转的塔
    private MapTile pendingRotateTile;   // 塔所在格子
    private bool isRotatingPlaced = false;

    // 攻击范围可视化
    private PlacementRange rangePreview;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // 供外部查询建造状态(塔交互等系统与建造流程互斥时用)
    public bool IsDragging => isDragging;
    public bool IsRotatingPlaced => isRotatingPlaced;

    // 判断鼠标是否悬停在纯 UI 上。
    // 不能用 EventSystem.IsPointerOverGameObject():相机挂了 PhysicsRaycaster 后,
    // 它会把 3D Collider(地图格子/塔)的命中也当成 UI,导致无法放置/确认/选塔。
    // 此处用 RaycastAll 后只认 GraphicRaycaster 的命中(真正的 UI 元素)。
    public static bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        PointerEventData ped = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, results);

        foreach (var r in results)
            if (r.module is GraphicRaycaster)
                return true;
        return false;
    }

    void Update()
    {
        // === 放置后旋转模式 ===
        if (isRotatingPlaced)
        {
            UpdatePlacedTowerRotation();
            return;
        }

        if (!isDragging) return;

        UpdateGhostPosition();

        // 左键松开 → 尝试放置(在 UI 上松开则忽略,避免误放)
        if (Input.GetMouseButtonUp(0))
        {
            if (IsPointerOverUI())
            {
                CancelDrag();  // 在 UI 上松开 → 取消拖拽
                return;
            }
            TryPlaceTower();
            CancelDrag();
        }

        // 右键或 ESC → 取消
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            CancelDrag();
            if (isRotatingPlaced) CancelPlacedRotation();
        }
    }

    // 由 UI 图标的 OnPointerDown 调用(按下即触发,配合松开放置)
    public void StartDrag(TowerType towerType)
    {
        if (towerType == null || towerType.towerPrefab == null)
        {
            Debug.LogWarning("[BuildManager] TowerType 或其 prefab 为空,无法开始拖拽。");
            return;
        }

        draggingTowerType = towerType;
        isDragging = true;

        // 创建 Ghost 虚影
        ghostInstance = Instantiate(towerType.towerPrefab);
        if (OperatorView.Attach(ghostInstance, gridMap, true)) return;
        SetupGhost(ghostInstance);
    }

    void UpdateGhostPosition()
    {
        if (ghostInstance == null) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0, gridMap.origin.y, 0));

        if (plane.Raycast(ray, out float enter))
        {
            Vector3 hit = ray.GetPoint(enter);

            if (gridMap.WorldToGrid(hit, out int x, out int y))
            {
                MapTile tile = gridMap.GetTile(x, y);
                Vector3 snapped = gridMap.GridToWorld(x, y);
                // 根据格子类型设置高度 + 该塔的高度偏移(补偿模型轴心)
                snapped.y = gridMap.GetDeployHeight(tile.tileType) + draggingTowerType.deployHeightOffset;
                ghostInstance.transform.position = snapped;

                // 应用旋转(只在 R 键手动旋转时改变)
                Quaternion extraRot = Quaternion.Euler(0f, currentYRotation, 0f);
                Quaternion baseRot = draggingTowerType.towerPrefab.transform.rotation;
                ghostInstance.transform.rotation = extraRot * baseRot;
            }
            else
            {
                // 地图外:Ghost 跟随鼠标但抬起一点,提示不能放
                ghostInstance.transform.position = hit + Vector3.up * 0.5f;
            }
        }

        // R 键手动顺时针旋转 90°
        if (Input.GetKeyDown(KeyCode.R))
        {
            currentYRotation += 90f;
            if (currentYRotation >= 360f) currentYRotation -= 360f;
        }
    }

    void TryPlaceTower()
    {
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0, gridMap.origin.y, 0));

        if (!plane.Raycast(ray, out float enter))
        {
            Debug.Log("[BuildManager] 鼠标未射到地面,取消放置。");
            return;
        }

        Vector3 hit = ray.GetPoint(enter);
        if (!gridMap.WorldToGrid(hit, out int x, out int y))
        {
            Debug.Log("[BuildManager] 鼠标在地图外,取消放置。");
            return;
        }

        if (!gridMap.CanDeploy(x, y, draggingTowerType.deployType))
        {
            Debug.Log($"[BuildManager] 格子 ({x},{y}) 无法部署 {draggingTowerType.deployType} 塔(类型不匹配或已有塔)。");
            return;
        }

        PlaceTower(x, y);
    }

    void PlaceTower(int x, int y)
    {
        // 金币扣除延迟到确认方向后(ConfirmPlacedRotation),此处只放置塔并进入旋转模式
        MapTile tile = gridMap.GetTile(x, y);
        Vector3 worldPos = gridMap.GridToWorld(x, y);
        // 根据格子类型设置高度 + 该塔的高度偏移(补偿模型轴心)
        worldPos.y = gridMap.GetDeployHeight(tile.tileType) + draggingTowerType.deployHeightOffset;

        // 用预制体自身的旋转 + 当前Y旋转
        Quaternion finalRot = Quaternion.Euler(0f, currentYRotation, 0f) * draggingTowerType.towerPrefab.transform.rotation;
        GameObject towerObj = Instantiate(draggingTowerType.towerPrefab, worldPos, finalRot);

        Tower tower = towerObj.GetComponent<Tower>();
        if (tower == null) tower = towerObj.AddComponent<Tower>();

        // 挂塔点击事件组件(EventSystem 点击选塔用)
        if (towerObj.GetComponent<TowerClickHandler>() == null)
            towerObj.AddComponent<TowerClickHandler>();

        tower.towerType = draggingTowerType;
        tower.PlaceTower(tile);
        tower.SetYRotation(currentYRotation);
        OperatorView.Attach(towerObj, gridMap, false);

        Debug.Log($"[BuildManager] 在格子 ({x},{y}) 放置了 {draggingTowerType.towerName},Y={worldPos.y}。等待确认方向后扣费。");

        // 进入放置后旋转模式:鼠标移动控制朝向,左键确认
        pendingRotateTower = tower;
        pendingRotateTile = tile;
        isRotatingPlaced = true;
        UpdateRangeIndicators();
    }

    // === 放置后旋转模式 ===

    void UpdatePlacedTowerRotation()
    {
        if (pendingRotateTower == null)
        {
            ClearRangeIndicators();
            isRotatingPlaced = false;
            return;
        }

        // 右键或 ESC → 撤回建造(金币尚未扣除,无需退还)
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            Debug.Log($"[BuildManager] 撤回建造:{pendingRotateTower.towerType?.towerName}(未扣费)。");
            CancelPlacedRotation();
            return;
        }

        // 鼠标相对塔位置的方向 → 旋转
        Vector3 towerPos = pendingRotateTower.transform.position;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0, gridMap.origin.y, 0));

        if (plane.Raycast(ray, out float enter))
        {
            Vector3 hit = ray.GetPoint(enter);
            Vector3 dir = hit - towerPos;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f)
            {
                float angle = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                angle = Mathf.Round(angle / 90f) * 90f;  // 90° 一档
                pendingRotateTower.SetYRotation(angle);
            }
        }

        // R 键顺时针旋转 90°
        if (Input.GetKeyDown(KeyCode.R))
        {
            float newAngle = pendingRotateTower.yRotation + 90f;
            if (newAngle >= 360f) newAngle -= 360f;
            pendingRotateTower.SetYRotation(newAngle);
        }

        // 更新攻击范围可视化
        UpdateRangeIndicators();

        // 左键点击 → 确认方向(结束旋转模式)
        if (Input.GetMouseButtonDown(0))
        {
            if (IsPointerOverUI())
            {
                CancelPlacedRotation();
                return;
            }

            // 重新射线获取点击位置(hit 在上面的 if 块里,作用域不够)
            Ray clickRay = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane clickPlane = new Plane(Vector3.up, new Vector3(0, gridMap.origin.y, 0));
            if (!clickPlane.Raycast(clickRay, out float clickEnter))
            {
                ConfirmPlacedRotation();
                return;
            }
            Vector3 clickHit = clickRay.GetPoint(clickEnter);

            // 点击地图:原地确认方向,不移动塔
            ConfirmPlacedRotation();
        }
    }

    void UpdateRangeIndicators()
    {
        if (!pendingRotateTower || !gridMap || pendingRotateTower.currentTile == null)
        {
            ClearRangeIndicators();
            return;
        }
        if (rangePreview == null) rangePreview = new PlacementRange();
        rangePreview.Show(gridMap, pendingRotateTower);
    }

    void ClearRangeIndicators() => rangePreview?.Hide();
    void OnDisable() => ClearRangeIndicators();
    void OnDestroy() => rangePreview?.Dispose();
    void ConfirmPlacedRotation()
    {
        // 确认方向后才扣金币(若不足则撤回建造)
        int cost = pendingRotateTower.towerType != null ? pendingRotateTower.towerType.towerCost : 0;
        if (!economy.Instance.TrySpend(cost))
        {
            Debug.Log($"[BuildManager] 金币不足!需要 {cost},当前 {economy.Instance.currentMoney}。撤回建造。");
            CancelPlacedRotation();
            return;
        }

        // 确认塔放置完成:允许塔开始攻击(未确认前 Update 里不会攻击/瞄准)
        pendingRotateTower.Confirm();

        Debug.Log($"[BuildManager] 确认塔朝向:{pendingRotateTower.yRotation}°,塔已永久放置,扣除金币 {cost}。");
        ClearRangeIndicators();
        // 只退出旋转模式,保留塔
        pendingRotateTower = null;
        pendingRotateTile = null;
        isRotatingPlaced = false;
    }

    void CancelPlacedRotation()
    {
        ClearRangeIndicators();
        // 撤回 = 销毁塔 + 清理格子引用 + 退出旋转模式
        // (金币在 ConfirmPlacedRotation 才扣,此处尚未扣费,无需退还)
        if (pendingRotateTower != null)
        {
            Destroy(pendingRotateTower.gameObject);
            if (pendingRotateTile != null)
                pendingRotateTile.placedTower = null;
        }
        pendingRotateTower = null;
        pendingRotateTile = null;
        isRotatingPlaced = false;
    }

    // 移动塔到新格子
    void MoveTowerTo(Tower tower, MapTile oldTile, int newX, int newY)
    {
        MapTile newTile = gridMap.GetTile(newX, newY);
        Vector3 newPos = gridMap.GridToWorld(newX, newY);
        newPos.y = gridMap.GetDeployHeight(newTile.tileType);

        oldTile.placedTower = null;
        newTile.placedTower = tower;
        tower.currentTile = newTile;
        tower.transform.position = newPos;
        pendingRotateTile = newTile;

        Debug.Log($"[BuildManager] 塔移动到格子 ({newX},{newY})");
    }

    void CancelDrag()
    {
        isDragging = false;
        draggingTowerType = null;
        if (ghostInstance != null) Destroy(ghostInstance);
    }

    // 把 Ghost 设成半透明 + 关闭碰撞器(避免干扰射线)
    void SetupGhost(GameObject ghost)
    {
        // 关闭所有 Collider
        foreach (var col in ghost.GetComponentsInChildren<Collider>())
            col.enabled = false;

        // 替换材质为半透明
        if (ghostMaterial != null)
        {
            foreach (var renderer in ghost.GetComponentsInChildren<Renderer>())
            {
                renderer.material = ghostMaterial;
            }
        }
        else
        {
            // 没赋值材质的话,至少改个颜色提示
            foreach (var renderer in ghost.GetComponentsInChildren<Renderer>())
            {
                renderer.material.color = new Color(1f, 1f, 1f, 0.5f);
            }
        }
    }
  
}
