using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// 挂在 UI 图标上,按住图标拖拽进入建造模式(Ghost 出现并跟随鼠标,松开放置)。
// 需要图标上有 Image + Raycast Target = true,场景里有 EventSystem。
// 用 OnPointerDown(按下即触发)配合 BuildManager.Update 里的 GetMouseButtonUp,实现"按住拖拽→松开放置"。
public class TowerDragIcon : MonoBehaviour, IPointerDownHandler
{
    public TowerDatabase database;  // 拖入 TowerDatabase.asset
    public string towerName;        // 这个图标对应的塔名字(需与 database 里某塔的 towerName 完全一致)

    // 取出这个图标对应的塔种类(按名字查找)
    TowerType GetTowerType()
    {
        if (database == null || database.towers == null) return null;
        if (string.IsNullOrEmpty(towerName)) return null;

        foreach (var t in database.towers)
        {
            if (t.towerName == towerName) return t;
        }
        return null;
    }

    // 鼠标按下图标时触发(不需要抬起,长按拖拽用)
    public void OnPointerDown(PointerEventData eventData)
    {
        if (BuildManager.Instance == null)
        {
            Debug.LogWarning("[TowerDragIcon] 场景中没有 BuildManager,无法拖拽。");
            return;
        }

        TowerType towerType = GetTowerType();
        if (towerType == null)
        {
            Debug.LogWarning($"[TowerDragIcon] {gameObject.name} 在 database 中找不到名为 '{towerName}' 的塔。");
            return;
        }

        // 只在左键按下时触发
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            BuildManager.Instance.StartDrag(towerType);
        }
    }
}
