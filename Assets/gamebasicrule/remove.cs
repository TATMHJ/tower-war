using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 塔交互系统(方案3:EventSystem 事件驱动):
// - 塔被点击时由 TowerClickHandler 调用 Select()(相机需挂 PhysicsRaycaster,启动时自动添加)
// - 点击空白处/右键取消选择;拆除按钮销毁塔并返还部分金币(比例可配)
// - 拖拽建塔、放置后旋转确认期间不响应(与 BuildManager 互斥)
// 注:类名与文件名 remove.cs 保持一致(Unity 要求文件名=类名)
public class remove : MonoBehaviour
{
    public static remove Instance;

    [Header("设置")]
    [Tooltip("拆除塔时返还的金币比例(0~1)")]
    public float refundRatio = 0.5f;

    // 当前选中的塔
    private Tower selectedTower;

    // 代码生成的交互面板
    private GameObject panel;
    private Text infoText;
    private Text removeBtnText;
    private Canvas canvas;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    void Start()
    {
        EnsureEventSystem();

        canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("UICanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }
        CreatePanel();
        panel.SetActive(false);
    }

    // 确保点击事件链路可用:
    // 1. 主相机挂 PhysicsRaycaster(把 UGUI 事件打到 3D 物体,塔的 IPointerClickHandler 才能触发)
    // 2. 场景有 EventSystem 且带输入模块(按钮/点击事件都依赖它)
    void EnsureEventSystem()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[TowerInteract] 找不到 tag 为 MainCamera 的相机,点击塔功能无法工作!");
        }
        else if (cam.GetComponent<PhysicsRaycaster>() == null)
        {
            cam.gameObject.AddComponent<PhysicsRaycaster>();
            Debug.Log("[TowerInteract] 已为主相机添加 PhysicsRaycaster。");
        }

        EventSystem es = FindObjectOfType<EventSystem>();
        if (es == null)
        {
            es = new GameObject("EventSystem").AddComponent<EventSystem>();
            Debug.Log("[TowerInteract] 已创建 EventSystem。");
        }
        if (es.GetComponent<BaseInputModule>() == null)
        {
            es.gameObject.AddComponent<StandaloneInputModule>();
            Debug.Log("[TowerInteract] EventSystem 缺少输入模块,已补挂 StandaloneInputModule。");
        }
    }

    void Update()
    {
        // 与建造流程互斥:拖拽建塔/放置后旋转模式时不响应交互
        if (BuildManager.Instance != null &&
            (BuildManager.Instance.IsDragging || BuildManager.Instance.IsRotatingPlaced))
            return;

        // 选中的塔被外部销毁 → 清理面板
        if (selectedTower == null)
        {
            if (panel != null && panel.activeSelf) Deselect();
            return;
        }

        // 右键取消选择
        if (Input.GetMouseButtonDown(1))
        {
            Deselect();
            return;
        }

        // 左键:点到非 UI 的空白/其他物体时取消选择(选塔由 TowerClickHandler 事件触发)
        if (Input.GetMouseButtonDown(0))
        {
            if (BuildManager.IsPointerOverUI())
                return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit) &&
                hit.transform.GetComponentInParent<Tower>() != null)
                return;  // 点的是塔,交给 TowerClickHandler 处理

            Deselect();
        }
    }

    // === 选中/取消 ===

    public void Select(Tower tower)
    {
        if (tower == null || tower.towerType == null) return;

        // 与建造流程互斥:拖拽建塔/放置后旋转确认时不允许选中
        if (BuildManager.Instance != null &&
            (BuildManager.Instance.IsDragging || BuildManager.Instance.IsRotatingPlaced))
            return;

        selectedTower = tower;
        RefreshInfo();
        panel.SetActive(true);
        Debug.Log($"[TowerInteract] 选中塔:{tower.towerType.towerName}");
    }

    public void Deselect()
    {
        selectedTower = null;
        if (panel != null) panel.SetActive(false);
    }

    // === 拆除按钮 ===

    void OnRemoveClicked()
    {
        if (selectedTower == null) return;

        int refund = selectedTower.towerType != null
            ? Mathf.FloorToInt(selectedTower.towerType.towerCost * refundRatio)
            : 0;
        if (economy.Instance != null) economy.Instance.AddMoney(refund);

        MapTile tile = selectedTower.currentTile;
        if (tile != null) tile.placedTower = null;

        Debug.Log($"[TowerInteract] 拆除 {selectedTower.towerType?.towerName},返还 {refund} 金币。");
        Destroy(selectedTower.gameObject);
        Deselect();
    }

    // === 面板刷新 ===

    void RefreshInfo()
    {
        TowerType tt = selectedTower.towerType;
        int refund = Mathf.FloorToInt(tt.towerCost * refundRatio);
        infoText.text = $"{tt.towerName}  Lv.{selectedTower.towerLevel + 1}\n" +
                        $"伤害:{tt.towerDamage}   射程:{tt.towerRange}   攻速:{tt.towerAttackSpeed:F1}/s\n" +
                        $"造价:{tt.towerCost}   部署:{(tt.deployType == DeployType.Ground ? "地面" : "高台")}";
        removeBtnText.text = $"拆除 +{refund}";
    }

    // === 代码生成 UI ===

    void CreatePanel()
    {
        Font font = LoadFont();

        panel = new GameObject("TowerPanel");
        panel.transform.SetParent(canvas.transform, false);
        RectTransform rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 20f);
        rt.sizeDelta = new Vector2(340f, 150f);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.14f, 0.92f);

        // 塔信息文本(顶部)
        infoText = CreateText("Info", font, 16, TextAnchor.UpperLeft, Color.white);
        RectTransform iT = infoText.rectTransform;
        iT.SetParent(panel.transform, false);
        iT.anchorMin = new Vector2(0f, 1f);
        iT.anchorMax = new Vector2(1f, 1f);
        iT.pivot = new Vector2(0.5f, 1f);
        iT.anchoredPosition = new Vector2(0f, -10f);
        iT.sizeDelta = new Vector2(-24f, 88f);

        // 拆除按钮(左下)
        Button removeBtn = CreateButton("RemoveButton", "拆除", font,
            new Vector2(0.08f, 0.08f), new Vector2(140f, 38f),
            new Color(0.75f, 0.25f, 0.2f));
        removeBtn.onClick.AddListener(OnRemoveClicked);
        removeBtnText = removeBtn.GetComponentInChildren<Text>();

        // 关闭按钮(右下)
        Button closeBtn = CreateButton("CloseButton", "关闭", font,
            new Vector2(0.92f, 0.08f), new Vector2(140f, 38f),
            new Color(0.35f, 0.35f, 0.4f));
        closeBtn.onClick.AddListener(Deselect);
    }

    Button CreateButton(string name, string label, Font font,
        Vector2 anchor, Vector2 size, Color color)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(panel.transform, false);
        RectTransform brt = btnObj.AddComponent<RectTransform>();
        brt.anchorMin = anchor;
        brt.anchorMax = anchor;
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = Vector2.zero;
        brt.sizeDelta = size;
        Image img = btnObj.AddComponent<Image>();
        img.color = color;
        Button btn = btnObj.AddComponent<Button>();

        Text txt = CreateText("Text", font, 18, TextAnchor.MiddleCenter, Color.white);
        txt.rectTransform.SetParent(btnObj.transform, false);
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero;
        txt.rectTransform.offsetMax = Vector2.zero;
        txt.text = label;
        return btn;
    }

    Text CreateText(string name, Font font, int size, TextAnchor anchor, Color color)
    {
        GameObject go = new GameObject(name);
        Text t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    Font LoadFont()
    {
        Font f = null;
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (f == null)
        {
            try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        }
        return f;
    }
}
