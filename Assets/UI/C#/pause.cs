using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class pause : MonoBehaviour
{
    [Header("UI 组件")]
    [SerializeField] private Image pauseButtonImage; // 按钮上的 Image 组件
    [SerializeField] private Sprite pauseSprite;    // 暂停状态的图片
    [SerializeField] private Sprite resumeSprite;   // 继续状态的图片
    [SerializeField] private GameObject pausepanel; // 暂停面板
   

    [Header("状态")]
    private bool isPaused = false;

    void Awake()
    {
        var hp=GetComponent<life>();
        var cash=GetComponent<economy>();
        if (hp && cash && hp.hpimage && hp.gameOverPanel && cash.moneyText && cash.moneyImage && pausepanel && pauseButtonImage)
            gameObject.AddComponent<BattleHud>().Setup(this,pausepanel,pauseButtonImage,hp,cash);
    }

    void Start()
    {
        // 初始化按钮图片为暂停图标
        if (pauseButtonImage != null && pauseSprite != null)
        {
            pauseButtonImage.sprite = pauseSprite;
        }
        // 初始化��藏暂停面板
        pausepanel.SetActive(false);
    }

    void Update()
    {
        // 监听 Escape 键
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            TogglePause();
        }
    }

    // 供 Button 的 OnClick 事件调用的方法
    public void OnPauseButtonClick()
    {
        TogglePause();
    }

    private void TogglePause()
    {
        var hp = GetComponent<life>();
        if (hp && hp.hp <= 0) return;
        isPaused = !isPaused;

        if (isPaused)
        {
            // 暂停游戏并显示暂停面板
            pausepanel.SetActive(true);
            Time.timeScale = 0f;
            // 切换按钮图片为继续图标
            if (pauseButtonImage != null && resumeSprite != null)
            {
                pauseButtonImage.sprite = resumeSprite;
            }
        }
        else
        {
            // 继续游戏并隐藏暂停面板
            pausepanel.SetActive(false);
            Time.timeScale = 1f;
            // 切换按钮图片为暂停图标
            if (pauseButtonImage != null && pauseSprite != null)
            {
                pauseButtonImage.sprite = pauseSprite;
            }
        }
    }
}

