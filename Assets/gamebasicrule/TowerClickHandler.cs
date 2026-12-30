using UnityEngine;
using UnityEngine.EventSystems;

// 塔点击处理:挂在塔物体上(BuildManager 放置塔时自动添加,无需手动配置)。
// 依赖:主相机挂 PhysicsRaycaster(remove.cs 启动时自动添加)。
// UI 挡住时 EventSystem 会优先把事件给 UI,3D 物体收不到,天然互斥。
public class TowerClickHandler : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        // 只响应左键
        if (eventData.button != PointerEventData.InputButton.Left) return;

        // 双保险:点在 UI 上时不选塔
        // (不能用 IsPointerOverGameObject:相机挂 PhysicsRaycaster 后塔的 Collider 也会命中)
        if (BuildManager.IsPointerOverUI())
            return;

        Tower tower = GetComponentInParent<Tower>();
        if (tower == null) return;

        if (remove.Instance == null)
        {
            Debug.LogWarning("[TowerInteract] 点击了塔,但场景中没有 remove 脚本!请把 remove 组件挂到场景任意物体上。");
            return;
        }

        Debug.Log($"[TowerInteract] 事件触发:点击了塔 {tower.towerType?.towerName}");
        remove.Instance.Select(tower);
    }
}
