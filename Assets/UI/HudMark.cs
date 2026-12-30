using UnityEngine;
using UnityEngine.UI;

// 使用 UI 网格绘制图标与切角底板，跟随 Canvas 缩放。
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HudMark : MaskableGraphic
{
    public HudMark() { useLegacyMeshGeneration=false; }
    public override Texture mainTexture => Texture2D.whiteTexture;
    public enum Shape { Plate, Shield, Credits, Pause, Play, Bow, Cannon, Wave, Slash }
    public Shape shape;
    VertexHelper buffer;
    Rect bounds;
    Vector2 P(float x,float y) => new Vector2(bounds.x+x*bounds.width/40f,bounds.y+y*bounds.height/40f);
    void Poly(params Vector2[] points)
    {
        int n=buffer.currentVertCount;
        foreach(var point in points) buffer.AddVert(point,color,Vector2.zero);
        for(int i=2;i<points.Length;i++) buffer.AddTriangle(n,n+i-1,n+i);
    }
    void Line(float x,float y,float u,float v,float thickness)
    {
        var a=P(x,y); var b=P(u,v);
        var d=Vector2.Perpendicular(b-a).normalized*(bounds.height*thickness/80f);
        Poly(a+d,b+d,b-d,a-d);
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        buffer=vh; bounds=rectTransform.rect; vh.Clear();
        switch(shape)
        {
            case Shape.Plate:
                float cut=Mathf.Min(13,bounds.height*.21f);
                Poly(bounds.min,P(0,40),bounds.max,new Vector2(bounds.xMax,bounds.yMin+cut),new Vector2(bounds.xMax-cut,bounds.yMin));break;
            case Shape.Shield:
                Poly(P(3,35),P(37,35),P(35,17),P(29,9),P(20,3),P(11,9),P(5,17));break;
            case Shape.Credits:
                Poly(P(2,27),P(20,37),P(38,27),P(20,17));
                for(int y=20;y>=12;y-=8){Line(3,y,20,y-9,4);Line(20,y-9,37,y,4);}break;
            case Shape.Pause: Line(13,6,13,34,8);Line(27,6,27,34,8);break;
            case Shape.Play: Poly(P(10,4),P(35,20),P(10,36));break;
            case Shape.Bow:
                Line(5,31,20,22,3);Line(35,31,20,22,3);Line(5,31,20,10,1.4f);Line(35,31,20,10,1.4f);
                Line(20,4,20,32,4); Poly(P(15,30),P(20,39),P(25,30));Line(14,6,26,6,3);break;
            case Shape.Cannon:
                Line(16,17,33,31,7);Line(30,32,35,26,5);Line(4,6,35,6,4);
                Poly(P(6,10),P(10,22),P(21,22),P(29,10));break;
            case Shape.Wave:
                for(int y=7;y<=25;y+=9){Line(4,y,20,y+8,4);Line(20,y+8,36,y,4);}break;
            case Shape.Slash: Poly(P(0,0),P(9,40),P(40,40),P(31,0));break;
        }
    }
}


