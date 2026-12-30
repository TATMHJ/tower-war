using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using static GridPainting;

public class GridPainter : EditorWindow
{
    [SerializeField] GridMap grid;
    [SerializeField] GridLevel level;
    [SerializeField] int width=16,height=12,brush=1,tool;
    [SerializeField] float size=3;
    [SerializeField] Vector3 origin;
    [SerializeField] bool draw,showGrid=true,coords,paths,help=true;
    Vector2 scroll;
    string result;
    readonly List<Vector3[]> lines=new List<Vector3[]>();
    readonly HashSet<Vector2Int> stroke=new HashSet<Vector2Int>();
    Vector2Int start,last;
    bool dragging,rect;
    int control;
    TileMap paint;
    static readonly string[] Tips={
        "敌人可通行，不能放塔。","地面塔可部署，敌人也可通行。","高台塔可部署，地面敌人不能通行。",
        "恢复为深灰底板，不能通行或部署。","敌人的出生点。新增入口追加到出兵列表末尾。","敌人要抵达的目标。多个基地时敌人会随机选择。"};

    [MenuItem("Tools/地图绘制器")]
    public static void ShowPainter() => Open(FindObjectOfType<GridMap>());
    public static void Open(GridMap g)
    {
        var w=GetWindow<GridPainter>("地图绘制器");
        w.minSize=new Vector2(320,440);
        w.Bind(g);
        w.Show();
    }
    void OnEnable()
    {
        SceneView.duringSceneGui+=SceneGUI;
        Undo.undoRedoPerformed+=Changed;
        EditorApplication.playModeStateChanged+=Mode;
        if(!grid) Bind(FindObjectOfType<GridMap>());
    }
    void OnDisable()
    {
        SceneView.duringSceneGui-=SceneGUI;
        Undo.undoRedoPerformed-=Changed;
        EditorApplication.playModeStateChanged-=Mode;
        Cancel();
    }
    void Mode(PlayModeStateChange state){draw=false;Cancel();Changed();}
    void Bind(GridMap g)
    {
        draw=false;Cancel();grid=g;level=null;Changed();
    }
    void Changed()
    {
        if (dragging) Cancel();
        if (!grid || !grid.transform.Find(Root)) draw=false;
        result=null; lines.Clear();
        if(grid)
        {
            width=grid.width;height=grid.height;size=grid.tileSize;origin=grid.origin;
            if(paths && grid.IsInitialized) CheckNow();
        }
        Repaint();SceneView.RepaintAll();
    }
    void CheckNow(){result=Check(grid,lines);SceneView.RepaintAll();}
    bool Confirm(string text)=>EditorUtility.DisplayDialog("地图绘制器",text,"继续","取消");
    bool CanBuild()=>grid.transform.Find(Root) || grid.gameObject.scene.path!="Assets/Scenes/SampleScene.unity" ||
        Confirm("将隐藏原来的地形和工业场景，按当前网格生成基础模型。原对象不会删除。可用 Ctrl+Z 撤销。");
    void Cancel()
    {
        if(control!=0 && GUIUtility.hotControl==control) GUIUtility.hotControl=0;
        dragging=false;stroke.Clear();control=0;SceneView.RepaintAll();
    }
    static bool Button(string name,string tip)=>GUILayout.Button(new GUIContent(name,tip),GUILayout.Height(25));
    static void Title(string title){EditorGUILayout.Space(6);EditorGUILayout.LabelField(title,EditorStyles.boldLabel);}
    void OnGUI()
    {
        scroll=EditorGUILayout.BeginScrollView(scroll);
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            var next=(GridMap)EditorGUILayout.ObjectField("场景网格",grid,typeof(GridMap),true);
            if(next!=grid) Bind(next);
            if(!grid || EditorUtility.IsPersistent(grid) || !grid.gameObject.scene.isLoaded)
                EditorGUILayout.HelpBox("请打开关卡场景，将场景中的 GridMap 拖入上方。",MessageType.Info);
            else Panel();
        }
        EditorGUILayout.EndScrollView();
    }
    void Panel()
    {
        bool ready=grid.IsInitialized;
        Title("关卡数据");
        level=(GridLevel)EditorGUILayout.ObjectField("地图文件",level,typeof(GridLevel),false);
        EditorGUILayout.BeginHorizontal();
        using(new EditorGUI.DisabledScope(!ready))
        {
            if(Button("保存为…","将场景网格另存为地图文件")) Save(true);
            using(new EditorGUI.DisabledScope(!level))
                if(Button("覆盖保存","更新选中的地图文件")) Save(false);
        }
        using(new EditorGUI.DisabledScope(!level))
            if(Button("加载地图","用选中的文件替换场景网格和基础模型"))
            {
                if(!Valid(level)) EditorUtility.DisplayDialog("无法加载","地图数据不完整或尺寸超出范围。","关闭");
                else if(Confirm("加载 "+level.name+" 将替换当前布局。未保存的改动可通过撤销找回。") && CanBuild())
                {Edit(grid,"加载地图",()=>Apply(grid,level)); Changed();}
            }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("打开窗口即读取当前场景。保存地图文件后，还需 Ctrl+S 保存场景。",MessageType.None);
        Title("网格设置");
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("列",GUILayout.Width(20));width=Mathf.Clamp(EditorGUILayout.IntField(width),1,128);
        GUILayout.Label("行",GUILayout.Width(20));height=Mathf.Clamp(EditorGUILayout.IntField(height),1,128);
        GUILayout.Label("格长",GUILayout.Width(34));size=Mathf.Clamp(EditorGUILayout.FloatField(size),.1f,100);
        EditorGUILayout.EndHorizontal();
        origin=EditorGUILayout.Vector3Field("原点（左下角，沿 X/Z 展开）",origin);
        EditorGUILayout.BeginHorizontal();
        if(Button("新建空图","清空布局并使用以上尺寸") && Confirm("清空当前格子和入口？已保存的地图文件不会改变。") && CanBuild()) Resize(false);
        using(new EditorGUI.DisabledScope(!ready))
            if(Button("应用尺寸","保留重叠区域，裁掉超出部分") && Confirm("按左下角对齐，超出新范围的格子会被裁掉。") && CanBuild()) Resize(true);
        EditorGUILayout.EndHorizontal();
        if(!ready)return;
        Title($"绘制工具    {grid.width} × {grid.height}");
        EditorGUILayout.BeginHorizontal();
        if(Button(draw?"暂停绘制":"开始绘制","在 Scene 视图中启用或暂停鼠标绘制"))
        {
            if(draw){draw=false;Cancel();}
            else if(CanBuild())
            {
                if(!grid.transform.Find(Root) || grid.scanFromSceneOnAwake)
                    Edit(grid,"生成基础地图",()=>{});
                draw=true; Frame();
            }
        }
        if(Button("俯视网格","仅调整 Scene 视图，不移动游戏相机")) Frame();
        EditorGUILayout.EndHorizontal();
        tool=GUILayout.Toolbar(tool,new[]{"画笔","橡皮擦","矩形填充"});
        for(int i=0;i<6;i+=2)
        {
            EditorGUILayout.BeginHorizontal();
            for(int j=i;j<i+2;j++)
            {
                var c=GUI.backgroundColor; GUI.backgroundColor=Colors[j]*1.45f;
                if(Button((brush==j?"● ":"")+(j+1)+"  "+Names[j],Tips[j])){brush=j;if(tool==1)tool=0;}
                GUI.backgroundColor=c;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.HelpBox(Tips[tool==1?3:brush],MessageType.Info);
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.BeginHorizontal();
        showGrid=GUILayout.Toggle(showGrid,"网格");coords=GUILayout.Toggle(coords,"坐标");
        paths=GUILayout.Toggle(paths,"路线预览");
        EditorGUILayout.EndHorizontal();
        if(EditorGUI.EndChangeCheck()){if(paths)CheckNow();SceneView.RepaintAll();}
        EditorGUILayout.BeginHorizontal();
        if(Button("检查连通性","使用游戏的 A* 检查每个入口到每个基地"))CheckNow();
        if(Button("同步入口","保留有效入口顺序，删除失效项并追加新入口"))
        {Undo.RecordObject(grid,"同步入口");grid.SyncEntrances();EditorUtility.SetDirty(grid);CheckNow();}
        EditorGUILayout.EndHorizontal();
        if(result!=null)EditorGUILayout.HelpBox(result,result.StartsWith("检查通过")?MessageType.Info:MessageType.Warning);
        var sp=grid.GetSpawnPoints();
        EditorGUILayout.LabelField("出兵编号   "+string.Join("   ",sp.Select((p,i)=>$"{i} → ({p.gridX},{p.gridY})")),EditorStyles.wordWrappedLabel);
        help=EditorGUILayout.Foldout(help,"操作说明与快捷键",true);
        if(help)EditorGUILayout.HelpBox("① 先保存当前布局，点开始绘制，移到场景视图。\n② 左键拖动画格，右键擦除，Shift 拖动填矩形。松开提交一笔，Esc 取消。按 1～6 切换笔刷，Alt 保留视角操作。\n③ Ctrl+Z 撤销，Ctrl+Y 重做。开启路线预览检查连通性。\n④ 删除入口会使后续编号前移，请核对波次。新地图尺寸不会自动调整游戏相机。\n⑤ 保存为地图文件，再按 Ctrl+S 保存场景。载入时先在地图文件栏选择资源。",MessageType.None);
    }
    void Frame()
    {
        if(Selection.activeGameObject==grid.gameObject) Selection.activeGameObject=null;
        var v=SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        v.LookAt(grid.origin+new Vector3(grid.width,0,grid.height)*grid.tileSize*.5f,
            Quaternion.Euler(90,0,0),Mathf.Max(grid.width,grid.height)*grid.tileSize*.72f,true,true);
        v.Focus();
    }
    void Resize(bool keep)
    {
        var l=ScriptableObject.CreateInstance<GridLevel>();
        l.width=width;l.height=height;l.size=size;l.origin=origin;
        l.groundHeight=grid.groundSlotHeight;l.platformHeight=grid.platformSlotHeight;
        l.cells=Enumerable.Repeat(TileMap.Blocked,width*height).ToArray();
        if(keep)
        {
            l.entrances=grid.GetSpawnPoints().ToArray();
            for(int x=0;x<Mathf.Min(grid.width,width);x++)
                for(int y=0;y<Mathf.Min(grid.height,height);y++) l.cells[x*height+y]=grid.GetTile(x,y).tileType;
        }
        Edit(grid,"重设地图",()=>Apply(grid,l));
        DestroyImmediate(l);if(!keep)level=null;Changed();Frame();
    }
    void Save(bool copy)
    {
        string path=copy?EditorUtility.SaveFilePanelInProject("保存地图","Level","asset","选择地图保存位置","Assets/Maps"):AssetDatabase.GetAssetPath(level);
        if(string.IsNullOrEmpty(path))return;
        var obj=AssetDatabase.LoadMainAssetAtPath(path);
        if(obj && !(obj is GridLevel)){EditorUtility.DisplayDialog("无法覆盖","请选择地图文件或新文件名。","关闭");return;}
        if(obj && !Confirm("覆盖地图文件 "+obj.name+"？"))return;
        level=obj?(GridLevel)obj:CreateInstance<GridLevel>();
        if(obj) Undo.RecordObject(level,"覆盖地图文件");
        Capture(grid,level);
        if(!obj)AssetDatabase.CreateAsset(level,path);
        EditorUtility.SetDirty(level);AssetDatabase.SaveAssetIfDirty(level);
        ShowNotification(new GUIContent("地图已保存"));
    }
    void Extend(Vector2Int p)
    {
        if(rect)
        {
            stroke.Clear();
            for(int x=Mathf.Min(start.x,p.x);x<=Mathf.Max(start.x,p.x);x++)
                for(int y=Mathf.Min(start.y,p.y);y<=Mathf.Max(start.y,p.y);y++)stroke.Add(new Vector2Int(x,y));
        }
        else
        {
            // 补齐快速拖动跳过的格子，拐角保持四方向连通。
            stroke.Add(last);
            int steps=Mathf.Max(Mathf.Abs(p.x-last.x),Mathf.Abs(p.y-last.y));
            var a=last;
            for(int i=1;i<=steps;i++)
            {
                var b=Vector2Int.RoundToInt(Vector2.Lerp(last,p,i/(float)steps));
                stroke.Add(new Vector2Int(b.x,a.y));stroke.Add(b);a=b;
            }
        }
        last=p;
    }
    void Commit()
    {
        stroke.RemoveWhere(p=>grid.GetTile(p.x,p.y).tileType==paint);
        if(stroke.Count>0)
            Edit(grid,"绘制"+Names[(int)paint],()=>{
                foreach(var p in stroke)grid.SetTileType(p.x,p.y,paint);
            },stroke);
        Cancel();result=null;lines.Clear();if(paths)CheckNow();Repaint();
    }
    void SceneGUI(SceneView view)
    {
        if(!grid || !grid.IsInitialized || EditorApplication.isPlayingOrWillChangePlaymode || !grid.gameObject.scene.isLoaded)return;
        Event e=Event.current;
        if(e.type==EventType.Repaint)
        {
            var z=Handles.zTest;
            Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
            using(new Handles.DrawingScope(new Color(1,1,1,.32f)))
            {
                if(draw && showGrid)
                {
                    var o=grid.origin;
                    for(int i=0;i<=grid.width;i++){
                        var a=o+Vector3.right*i*grid.tileSize; Handles.DrawLine(a,a+Vector3.forward*grid.height*grid.tileSize);}
                    for(int i=0;i<=grid.height;i++){
                        var a=o+Vector3.forward*i*grid.tileSize; Handles.DrawLine(a,a+Vector3.right*grid.width*grid.tileSize);}
                }
                if(draw && coords)
                    for(int x=0;x<grid.width;x++)for(int y=0;y<grid.height;y++)
                        Handles.Label(grid.GridToWorld(x,y),$"{x},{y}",EditorStyles.whiteMiniLabel);
                if(paths){Handles.color=Color.green;foreach(var line in lines)Handles.DrawAAPolyLine(4,line);}
            }
            Handles.zTest=z;
        }
        if(!draw || !grid.transform.Find(Root))return;
        int id=GUIUtility.GetControlID(84731,FocusType.Passive);
        if(e.type==EventType.KeyDown && !e.alt && !e.control)
        {
            int index=(int)e.keyCode-(int)KeyCode.Alpha1;
            if(index>=0 && index<6){brush=index;if(tool==1)tool=0;e.Use();Repaint();view.Repaint();}
            if(e.keyCode==KeyCode.Escape){if(!dragging)draw=false;Cancel();e.Use();Repaint();}
        }
        if(e.alt && !dragging)return;
        var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
        int x0=0,y0=0;
        bool inside=new Plane(Vector3.up,grid.origin).Raycast(ray,out float t) &&
            grid.WorldToGrid(ray.GetPoint(t),out x0,out y0);
        var pos=new Vector2Int(x0,y0);
        if(e.type==EventType.Layout && inside)HandleUtility.AddDefaultControl(id);
        if(e.type==EventType.MouseMove)view.Repaint();
        if(e.type==EventType.MouseDown && inside && (e.button==0||e.button==1) &&
            GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
        {
            GUIUtility.hotControl=control=id;dragging=true;start=last=pos;rect=tool==2||e.shift;
            paint=e.button==1||tool==1?TileMap.Blocked:(TileMap)brush;
            Extend(pos);e.Use();view.Repaint();
        }
        if(dragging && control==id)
        {
            if(e.type==EventType.MouseDrag){if(inside)Extend(pos);e.Use();view.Repaint();}
            if(e.rawType==EventType.MouseUp){if(inside)Extend(pos);Commit();e.Use();}
            if(e.type==EventType.Ignore)Cancel();
        }
        if(e.type!=EventType.Repaint)return;
        int kind=dragging?(int)paint:tool==1?3:brush;
        var color=Colors[kind];color.a=.82f;
        var dx=Vector3.right*grid.tileSize*.49f;
        var dz=Vector3.forward*grid.tileSize*.49f;
        void Highlight(Vector2Int p)
        {
            var a=grid.GridToWorld(p.x,p.y);
            Handles.DrawSolidRectangleWithOutline(new[]{a-dx-dz,a-dx+dz,a+dx+dz,a+dx-dz},color,Color.cyan);
        }
        if(dragging){foreach(var p in stroke)Highlight(p);}
        else if(inside) Highlight(pos);
        Handles.BeginGUI();
        GUI.Box(new Rect(10,10,315,25),Names[kind]+(inside?$"  ({x0},{y0})":"")+"   左键画 · 右键擦 · Esc 取消");
        Handles.EndGUI();
    }
}
