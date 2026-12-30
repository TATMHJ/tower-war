using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class economy : MonoBehaviour
{
    public static economy Instance;

    public int currentMoney = 20;
    public Text moneyText;         // 可选:不赋值则不更新UI
    public GameObject moneyImage;  // 可选:不赋值则不显示

    public int moneyGrowthRate = 1;

    // Start is called before the first frame update
    void Start()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        if (moneyImage != null) moneyImage.SetActive(true);
        StartCoroutine(EconomyGrowthCoroutine());
    }

    // Update is called once per frame
    void Update()
    {
        if (moneyText != null)
            moneyText.text = currentMoney.ToString();
    }// 扣钱,返回是否够钱
    public bool TrySpend(int amount)
    {
        if (currentMoney >= amount)
        {
            currentMoney -= amount;
            return true;
        }
        return false;
    }                                                                 

    public void AddMoney(int amount)
    {
        currentMoney += amount;
    }

    //经济自然增长(每秒 +1)
    public IEnumerator EconomyGrowthCoroutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(1f);
            currentMoney += moneyGrowthRate;
            Debug.Log("当前金钱数为：" + currentMoney);
        }
    }
  
   }

