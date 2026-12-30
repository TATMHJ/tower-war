using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.Linq;

public static class GridPainting
{
    public const string Root = "地图绘制器 · 基础地块";
    public static readonly string[] Names = { "道路", "地面部署位", "高台部署位", "障碍", "敌方入口", "我方基地" };
    public static readonly Color[] Colors = {
        new Color(.64f,.67f,.72f), new Color(1,.8f,.36f), Color.white,
        new Color(.23f,.26f,.33f), new Color(1,.25f,.23f), new Color(.17f,.72f,1) };

    public static GridLevel Capture(GridMap g, GridLevel level)
    {
        level.width=g.width; level.height=g.height; level.size=g.tileSize; level.origin=g.origin;
        level.groundHeight=g.groundSlotHeight; level.platformHeight=g.platformSlotHeight;
        level.cells=new TileMap[g.width*g.height];
        for(int x=0;x<g.width;x++)
            for(int y=0;y<g.height;y++) level.cells[x*g.height+y]=g.GetTile(x,y).tileType;
        level.entrances=g.GetSpawnPoints().Select(p=>new SpawnPoint{name=p.name,gridX=p.gridX,gridY=p.gridY}).ToArray();
        return level;
    }

    public static bool Valid(GridLevel l) => l && l.width>0 && l.height>0 && l.width<=128 && l.height<=128 &&
        l.size>=.1f && !float.IsInfinity(l.size) && l.cells!=null && l.cells.Length==l.width*l.height &&
        l.cells.All(t=>(uint)t<6);

    public static void Apply(GridMap g, GridLevel l)
    {
        if (!Valid(l)) throw new System.ArgumentException("地图尺寸或地块数据无效");
        g.width=l.width; g.height=l.height; g.tileSize=l.size; g.origin=l.origin;
        g.groundSlotHeight=l.groundHeight; g.platformSlotHeight=l.platformHeight;
        g.Initialize();
        for(int x=0;x<g.width;x++)
            for(int y=0;y<g.height;y++) g.SetTileType(x,y,l.cells[x*g.height+y]);
        g.SyncEntrances(l.entrances ?? new SpawnPoint[0]);
        g.scanFromSceneOnAwake=false;
    }

    public static string Check(GridMap g,List<Vector3[]> lines)
    {
        lines.Clear();
        var homes=g.FindEnemyHomes(); var goals=g.FindEnemyTargets();
        if(homes.Count==0 || goals.Count==0) return "请至少绘制一个敌方入口和一个我方基地。";
        var errors=new List<string>();
        var points=g.GetSpawnPoints();
        if(points.Count!=homes.Count || points.Any(p=>p==null || g.GetTile(p.gridX,p.gridY)?.tileType!=TileMap.enemyhome)
            || points.Select(p=>(p.gridX,p.gridY)).Distinct().Count()!=homes.Count)
            errors.Add("出生点配置与入口不一致，请同步入口。");
        // 出兵脚本随机选取基地，因此每种组合都需要可达。
        foreach(var h in homes)
        foreach(var b in goals)
        {
            var path=Astar.FindPath(g,h.gridX,h.gridY,b.gridX,b.gridY,g.IsWalkableForGround);
            if(path==null) errors.Add($"入口 ({h.gridX},{h.gridY}) 无法到达基地 ({b.gridX},{b.gridY})");
            else lines.Add(path.Select(p=>g.GridToWorld(p.x,p.y)).ToArray());
        }
        return errors.Count==0 ? $"检查通过，{lines.Count} 条地面路线均可达。" :
            string.Join("\n",errors.Take(8))+(errors.Count>8 ? $"\n共 {errors.Count} 项问题" : "");
    }

    static Material MaterialFor(int i)
    {
        const string folder="Assets/Maps";
        if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","Maps");
        string path=folder+"/Grid_"+((TileMap)i)+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m) return m;
        m=new Material(Shader.Find("Standard")){ color=Colors[i] };
        m.SetFloat("_Glossiness",.12f);
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static void Block(Transform parent,string name,Vector3 center,Vector3 scale,Material mat)
    {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.transform.position=center;
        go.transform.localScale=scale;
        go.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        go.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }

    // 只在首次切到基础地图时隐藏本项目原有的两组静态模型，不删除原件。
    public static void Build(GridMap g, ICollection<Vector2Int> changed=null)
    {
        var old=g.transform.Find(Root);
        var mats=Enumerable.Range(0,6).Select(MaterialFor).ToArray();
        bool full=!old || changed==null;
        if(!old && g.gameObject.scene.path=="Assets/Scenes/SampleScene.unity")
        {
            foreach(var obj in g.gameObject.scene.GetRootGameObjects())
            {
                if(obj.name=="Plane" && obj.TryGetComponent<MeshRenderer>(out var floor))
                {
                    Undo.RecordObject(floor,"隐藏旧底板");
                    floor.enabled=false;
                }
                if((obj.name=="Industrial Yard" || obj.name=="ground") && obj.activeSelf)
                {
                    Undo.RegisterCompleteObjectUndo(obj,"隐藏原场景模型");
                    obj.SetActive(false);
                }
            }
        }
        if(full && old) Undo.DestroyObjectImmediate(old.gameObject);
        var parent=full ? new GameObject(Root).transform : old;
        float s=g.tileSize;
        if(full)
        {
            parent.SetParent(g.transform,true);
            parent.position=Vector3.zero;
            Block(parent,"底板",g.origin+new Vector3(g.width*s/2,-s*.115f,g.height*s/2),
                new Vector3(g.width*s,s*.08f,g.height*s),mats[3]);
        }
        void Place(int x,int y)
        {
            var type=g.GetTile(x,y).tileType;
            var key=$"格 {x},{y}";
            if(!full)
            {
                var before=parent.Find(key);
                if(before) Undo.DestroyObjectImmediate(before.gameObject);
            }
            if(type==TileMap.Blocked) return;
            float top=type==TileMap.PlatformSlot ? Mathf.Max(.1f,g.platformSlotHeight-g.groundSlotHeight) :
                type==TileMap.enemyhome || type==TileMap.enemytarget ? s*.42f : 0;
            float h=top+s*.075f;
            Block(parent,key,g.GridToWorld(x,y)+Vector3.up*(top-h/2),
                new Vector3(s*.987f,h,s*.987f),mats[(int)type]);
            if(!full) Undo.RegisterCreatedObjectUndo(parent.GetChild(parent.childCount-1).gameObject,"绘制地块");
        }
        if(full)
        {
            for(int x=0;x<g.width;x++) for(int y=0;y<g.height;y++) Place(x,y);
            Undo.RegisterCreatedObjectUndo(parent.gameObject,"生成基础地图");
        }
        else foreach(var p in changed) Place(p.x,p.y);
    }

    public static void Edit(GridMap g,string label,System.Action action,ICollection<Vector2Int> changed=null)
    {
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(label);
        Undo.RegisterCompleteObjectUndo(g,label);
        try
        {
            action();
            g.scanFromSceneOnAwake=false;
            g.SyncEntrances();
            Build(g,changed);
            PrefabUtility.RecordPrefabInstancePropertyModifications(g);
            EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
            Undo.CollapseUndoOperations(group);
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }
}
