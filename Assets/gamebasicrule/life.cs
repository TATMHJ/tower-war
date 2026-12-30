using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class life : MonoBehaviour
{
    public int hp=3;
    public GameObject hpimage;
    public Text hpText;
    public GameObject gameOverPanel; // 游戏结束面板

    // Start is called before the first frame update
    void Start()
    {
        gameOverPanel.SetActive(false); // 游戏开始时隐藏游戏结束面板
        Time.timeScale = 1; // 游戏开始时时间缩放为1
        if (hpimage != null)
        {
            hpimage.SetActive(true);
        }
        if (hpText != null)
        {
            hpText.text = hp.ToString();
        }
        
    }

    // Update is called once per frame
    void Update()
    {
        if (hp <= 0 && !gameOverPanel.activeSelf)
        {
            gameOverPanel.SetActive(true); // 显示游戏结束面板
            Time.timeScale = 0; // 暂停游戏时间
            if (hpimage != null)
            {
                hpimage.SetActive(false);
            }
            Debug.Log("玩家生命耗尽");
            // 游戏结束逻辑
        }
        if (hpText != null)
        {
            hpText.text = hp.ToString();
        }
        
    }
    public void exitGame() // 退出游戏方法
    {
        Application.Quit();
    }
    public void restartGame() // 重新开始游戏方法
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            return;
        }
#endif
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
        
    }
}

