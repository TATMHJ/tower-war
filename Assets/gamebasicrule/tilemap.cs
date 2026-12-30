using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum TileMap
{
    Road,          // 路:敌人可走,塔不可部署
    GroundSlot,    // 地面位:敌人可走,塔可部署(地面干员)
    PlatformSlot,  // 高台位:敌人不可走,塔可部署(高台干员)
    Blocked ,      // 阻挡:敌人不可走,塔不可部署(纯背景/装饰)
   enemyhome,    // 首位:敌人可走,塔不可部署(首页)
   enemytarget,   // 目标位:敌人可走,塔不可部署(目标页)
    

}
[System.Serializable]
public class MapTile
{
    public int gridX;
    public int gridY;
    public TileMap tileType;
    public Tower placedTower;
}

// 出兵点配置(Inspector 可编辑,顺序即出兵顺序)
[System.Serializable]
public class SpawnPoint
{
    public string name = "";   // 可选:给这个出生点起个名字,方便辨识
    public int gridX;
    public int gridY;
}

// 网格地图容器:持有所有格子,处理坐标转换。XOZ 平面(2.5D 俯视)版本。
// 网格 (0,0) 在原点角(X 最小、Z 最小);X 增大向右、Y(即世界 Z)增大向远。
// 挂在场景里的一个空 GameObject 上,在 Inspector 配置尺寸/格子大小/原点。

