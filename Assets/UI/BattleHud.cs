using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Collections.Generic;
using Shape = HudMark.Shape;

// 以现有 Canvas 和数据源为基础，运行时建立战斗界面。
public sealed class BattleHud : MonoBehaviour
{
    static readonly Color Ink = new Color32(14,22,33,242), Cyan = new Color32(105,237,245,255),
        Gold = new Color32(255,231,134,255), White = new Color32(245,249,255,255),
        Muted = new Color32(176,194,210,255), Red = new Color32(255,112,110,255);
    static readonly Vector2 TL = new Vector2(0,1), TR = Vector2.one, BL = Vector2.zero, Mid = Vector2.one*.5f;
    Font font;
    life health;
    economy bank;
    levelmechanism level;
    Text wave, clock, rate;
    HudMark shield;
    readonly List<HudMark> bars = new List<HudMark>();
    readonly List<(CanvasGroup group,TowerType type,Text price)> cards = new List<(CanvasGroup,TowerType,Text)>();
    int prevHp=-1, prevMoney=-1, prevSecond=-1, prevWave=-2;

    static RectTransform Rect(Transform parent,string title,Vector2 anchor,float x,float y,float w,float h)
    {
        var r=new GameObject(title,typeof(RectTransform)).GetComponent<RectTransform>();
        r.gameObject.layer=parent.gameObject.layer;
        r.SetParent(parent,false); r.anchorMin=r.anchorMax=r.pivot=anchor;
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);return r;
    }
    static HudMark Mark(Transform p,Shape shape,Color tint,float x,float y,float w,float h)
    {
        var m=Rect(p,shape.ToString(),TL,x,-y,w,h).gameObject.AddComponent<HudMark>();
        m.shape=shape;m.color=tint;m.raycastTarget=false;return m;
    }
    static Image Bar(Transform p,Color tint,float x,float y,float w,float h)
    {
        var b=Rect(p,"Line",TL,x,-y,w,h).gameObject.AddComponent<Image>();
        b.color=tint;b.raycastTarget=false;return b;
    }
    Text Label(Transform p,string value,int size,Color tint,float x,float y,float w,float h,bool bold=false)
    {
        var t=Rect(p,"Label",TL,x,-y,w,h).gameObject.AddComponent<Text>();
        t.font=font;t.fontSize=size;t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        t.color=tint;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;t.text=value;
        t.resizeTextForBestFit=true;t.resizeTextMinSize=10;t.resizeTextMaxSize=size;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;return t;
    }
    static RectTransform Plate(Transform p,string name,Vector2 anchor,float x,float y,float w,float h,Color tint)
    {
        var r=Rect(p,name,anchor,x,y,w,h);
        Mark(r,Shape.Plate,new Color(0,0,0,.32f),0,4,w,h);
        Mark(r,Shape.Plate,tint,0,0,w,h);
        Bar(r,new Color(1,1,1,.24f),0,0,w,1);return r;
    }
    static void Click(RectTransform r,UnityAction action)
    {
        var button=r.gameObject.AddComponent<Button>();
        var face=r.GetComponentsInChildren<HudMark>(true)[1];face.raycastTarget=true;
        button.targetGraphic=face;button.onClick.AddListener(action);
        var colors=button.colors;colors.highlightedColor=new Color(1.3f,1.3f,1.3f);colors.pressedColor=Color.gray;button.colors=colors;
    }
    public void Setup(pause controller,GameObject overlay,Image oldButton,life hp,economy cash)
    {
        bank=cash;health=hp;level=FindObjectOfType<levelmechanism>();font=bank.moneyText.font;
        var parent=overlay.transform.parent.parent;
        var status=bank.moneyImage.transform.parent;
        var controls=overlay.transform.parent;
        foreach(var canvas in parent.GetComponentsInChildren<CanvasScaler>(true))
        {
            canvas.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.referenceResolution=new Vector2(1440,810);
            canvas.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        }
        var left=Plate(status,"基地与资金",TL,26,-24,354,80,Ink);
        Bar(left,Cyan,0,0,4,80);
        shield=Mark(left,Shape.Shield,Cyan,17,17,43,43);
        Bar(left,Ink,35,28,7,18);Bar(left,Ink,29.5f,33.5f,18,7);
        Label(left,"基地耐久",16,Muted,69,8,102,25);
        health.hpimage.SetActive(false);health.hpimage=null;
        health.hpText=Label(left,"",34,White,68,29,49,43,true);
        int count=Mathf.Clamp(hp.hp,1,10);
        for(int i=0;i<count;i++)bars.Add(Mark(left,Shape.Slash,Cyan,112+i*57f/count,45,54f/count,15));
        Bar(left,new Color(1,1,1,.2f),182,15,1,50);
        Mark(left,Shape.Credits,Gold,196,18,39,39);
        Label(left,"部署资金",16,Muted,246,8,100,25);
        bank.moneyImage.SetActive(false);bank.moneyImage=null;
        bank.moneyText=Label(left,"",33,Gold,244,29,102,43,true);
        rate=Label(left,"",13,Gold,194,55,48,19,true);rate.alignment=TextAnchor.MiddleCenter;
        var right=Plate(controls,"波次与计时",TR,-110,-24,242,74,Ink);
        Mark(right,Shape.Wave,Cyan,13,18,35,35);
        Label(right,"波次",15,Muted,56,7,70,22);
        wave=Label(right,"",25,White,55,27,82,37,true);
        Bar(right,new Color(1,1,1,.2f),139,15,1,44);
        Label(right,"作战时间",15,Muted,154,7,84,22);
        clock=Label(right,"",22,White,153,28,82,35,true);
        oldButton.gameObject.SetActive(false);
        var stop=Plate(controls,"暂停",TR,-26,-24,74,74,White);
        Click(stop,controller.OnPauseButtonClick);Mark(stop,Shape.Pause,Ink,17,17,40,40);
        foreach(var icon in parent.GetComponentsInChildren<TowerDragIcon>(true))
        {
            if(!icon.database)continue;
            var type=System.Array.Find(icon.database.towers,t=>t.towerName==icon.towerName);
            if(type==null)continue;
            var card=Plate(icon.transform.parent,icon.towerName+" 部署卡",BL,26+cards.Count*208,26,196,86,Ink);
            var group=card.gameObject.AddComponent<CanvasGroup>();
            var rt=(RectTransform)icon.transform;rt.SetParent(card,false);rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=rt.offsetMax=Vector2.zero;icon.GetComponent<Image>().color=Color.clear;
            bool bow=type.towerName=="Mechanical_crossbow";
            var accent=type.deployType==DeployType.Platform?Cyan:Gold;
            Bar(card,accent,0,0,4,86);Mark(card,bow?Shape.Bow:Shape.Cannon,accent,12,18,48,48);
            Label(card,bow?"机械弩":type.towerName=="Ground_artillery"?"地面重炮":type.towerName,21,White,69,9,122,33,true);
            Mark(card,Shape.Credits,Gold,68,48,22,22);
            var cost=Label(card,"",21,Gold,96,41,42,34,true);
            Label(card,type.deployType==DeployType.Platform?"高台":"地面",15,Muted,143,44,45,28);
            cards.Add((group,type,cost));
        }
        Modal(overlay,controller,false);
        Modal(health.gameOverPanel,controller,true);
    }
    void Modal(GameObject obj,pause controller,bool failed)
    {
        foreach(Transform child in obj.transform)child.gameObject.SetActive(false);
        obj.transform.SetAsLastSibling();var bg=obj.GetComponent<Image>();bg.sprite=null;bg.color=new Color(.018f,.036f,.066f,.74f);bg.raycastTarget=true;
        var box=Plate(obj.transform,failed?"任务失败":"作战暂停",Mid,0,0,468,236,Ink);
        var color=failed?Red:Cyan;
        Bar(box,color,0,0,468,4);
        Label(box,failed?"MISSION   FAILED":"OPERATION   PAUSED",15,color,34,28,400,25,true);
        Label(box,failed?"基地失守":"作战暂停",38,White,32,54,400,62,true);
        Bar(box,new Color(1,1,1,.17f),34,127,400,1);
        var main=Plate(box,"主操作",TL,34,-152,230,54,color);
        if(failed)Click(main,health.restartGame);else Click(main,controller.OnPauseButtonClick);
        Label(main,failed?"重新挑战":"继续作战",21,Ink,0,0,230,54,true).alignment=TextAnchor.MiddleCenter;
        var second=Plate(box,"次操作",TL,278,-152,156,54,new Color32(51,66,84,255));
        if(failed)Click(second,health.exitGame);else Click(second,health.restartGame);
        Label(second,failed?"退出游戏":"重新开始",19,White,0,0,156,54).alignment=TextAnchor.MiddleCenter;
    }
    void LateUpdate()
    {
        if(!health || !bank)return;
        if(prevHp!=health.hp)
        {
            prevHp=health.hp;shield.color=prevHp<=1?Red:Cyan;
            for(int i=0;i<bars.Count;i++)bars[i].color=i<prevHp?shield.color:new Color(1,1,1,.17f);
        }
        if(prevMoney!=bank.currentMoney)
        {
            prevMoney=bank.currentMoney;rate.text=$"{bank.moneyGrowthRate:+0;-0;0}/s";
            foreach(var card in cards)
            {
                bool can=prevMoney>=card.type.towerCost;
                card.group.alpha=can?1:.65f;card.price.color=can?Gold:Red;card.price.text=card.type.towerCost.ToString();
            }
        }
        int seconds=level?(int)level.levelTimer:(int)Time.timeSinceLevelLoad;
        if(prevSecond!=seconds){prevSecond=seconds;clock.text=$"{seconds/60:00}:{seconds%60:00}";}
        int index=level?level.currentWaveIndex:0;
        if(index!=prevWave){prevWave=index;int n=level?level.waves.Length:0;wave.text=n==0?"—":$"{Mathf.Clamp(index+1,0,n):00}/{n:00}";}
    }
}
