using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SelectList : MonoBehaviour
{
    private struct ItemInfo
    {
        public string name;
        public string sprite;
        public string description;

        public ItemInfo(string name, string sprite, string description)
        {
            this.name = name;
            this.sprite = sprite;
            this.description = description;
        }
    }
    
    [SerializeField]private GameObject itemPrefab;
    [SerializeField]private RectTransform itemParent;
    [SerializeField]private TextMeshProUGUI descriptionText;
    [SerializeField]private TextMeshProUGUI nameText;
    [SerializeField]private ItemInfo[] ItemInfos;
    [SerializeField]public int displayNum;
    [SerializeField]private float itemSpace;
    [SerializeField]private float moveSmooth;
    [SerializeField]private float dragSpeed;
    [SerializeField]private float scaleMultiplying;
    [SerializeField]private float alphaMultiplying;

    public event Action<int> SelectAction;
    
    private SelectItem[] items;
    private float displayWidth;
    private int offsetTimes;
    private int currentItemIndex;

    public int CurrentItemIndex
    {
        get { return currentItemIndex;}
        set
        {
            if (ItemInfos == null || ItemInfos.Length == 0)
            {
                currentItemIndex = 0;
                return;
            }

            currentItemIndex = Mathf.Clamp(value, 0, ItemInfos.Length - 1);
            if (nameText != null) nameText.text = ItemInfos[currentItemIndex].name;
            if (descriptionText != null) descriptionText.text = ItemInfos[currentItemIndex].description;
        }
    }
    private float[] distances;
    private float selectItemX;
    private bool isSelectMove;
    private bool isDrag;
    private bool isSelected;

    private int offsetTime = 0;

    private void Awake()
    {

    }

    private void Start()
    {
        //Init();
        //MoveItems(0);
        //SetItemsInfo();
    }
    /// <summary>
    /// 初始化
    /// </summary>
    public void Init()
    {
        if (ItemInfos == null || ItemInfos.Length == 0)
        {
            Debug.LogWarning($"[SelectList] {name} 没有可显示的数据，跳过初始化。请检查对应的配置表。");
            items = new SelectItem[0];
            return;
        }

        if (itemPrefab == null || itemParent == null)
        {
            Debug.LogWarning($"[SelectList] {name} 未配置 itemPrefab / itemParent，跳过初始化。");
            items = new SelectItem[0];
            return;
        }

        displayWidth = (displayNum - 1) * itemSpace;
        items = new SelectItem[displayNum];
        for (int i = 0; i < displayNum; i++)
        {
            SelectItem item = Instantiate(itemPrefab, itemParent).GetComponent<SelectItem>();
            item.itemIndex = i;
            items[i] = item;
        }

        Transform texts = transform.Find("Texts");
        if (texts != null)
        {
            Transform nameNode = texts.Find("Name");
            Transform descriptionNode = texts.Find("Description");
            if (nameNode != null) nameText = nameNode.GetComponent<TextMeshProUGUI>();
            if (descriptionNode != null) descriptionText = descriptionNode.GetComponent<TextMeshProUGUI>();
        }
    }
    /// <summary>
    /// 设置选项信息
    /// </summary>
    public void SetItemsInfo(string[] names, string[] sprites, string[] descriptions)
    {
        if (names.Length != sprites.Length || sprites.Length != descriptions.Length || descriptions.Length!= names.Length)
        {
            Debug.Log("选择数据不完整");
            return;
        }
        
        ItemInfos = new ItemInfo[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            ItemInfos[i] = new ItemInfo(names[i], sprites[i], descriptions[i]);
        }

        SelectAction = null;
        isSelected = false;
    }

    /// <summary>
    /// 选择
    /// </summary>
    public void Select(int itemIndex, int infoIndex, RectTransform itemRectTransform)
    {
        if (!isSelected && itemIndex == currentItemIndex)
        {
            SelectAction?.Invoke(infoIndex);
            isSelected = true;
        }
        else
        {
            isSelectMove = true;
            selectItemX = itemRectTransform.localPosition.x;
        }
    }

    /// <summary>
    /// 移动列表
    /// offsetTimes 偏移次数
    /// </summary>
    public void MoveItems(int offsetTimes)
    {
        if (items == null || items.Length == 0 || ItemInfos == null || ItemInfos.Length == 0)
        {
            return;
        }

        offsetTime = offsetTimes;
        int center = displayNum / 2;

        for (int i = 0; i < displayNum; i++)
        {
            float x = itemSpace * (i - center);
            items[i].rectTransform.localPosition = new Vector2(x, items[i].rectTransform.localPosition.y);

            int infoIndex = WrapIndex(offsetTimes + i - center);
            items[i].SetInfo(ItemInfos[infoIndex].sprite, ItemInfos[infoIndex].name,
                ItemInfos[infoIndex].description, infoIndex, this);
        }

        CurrentItemIndex = WrapIndex(offsetTimes);
        ItemControl();
    }

    /// <summary>把任意偏移折算成合法的数据下标（支持负数循环）。</summary>
    /// <param name="index">原始偏移</param>
    private int WrapIndex(int index)
    {
        int length = ItemInfos.Length;
        return ((index % length) + length) % length;
    }
    /// <summary>
    /// 监听按键
    /// </summary>
    public void ListenSelect()
    {
        if (ItemInfos == null || ItemInfos.Length == 0)
        {
            return;
        }

        if (Input.GetKeyDown("a"))
        {
            offsetTime--;
            MoveItems(offsetTime);
        }
        else if (Input.GetKeyDown("d"))
        {
            offsetTime++;
            MoveItems(offsetTime);
        }
        //ItemControl();
    }
    /// <summary>
    /// 改变选项的透明度与缩放
    /// </summary>
    public void ItemControl()
    {
        if (items == null || items.Length == 0)
        {
            return;
        }

        int center = displayNum / 2;
        for (int i = 0; i < displayNum; i++)
        {
            items[i].SetAlpha(0.8f);
            items[i].rectTransform.localScale = new Vector3(1, 1, 1);
        }

        items[center].SetAlpha(1);
        items[center].rectTransform.localScale = new Vector3(1.5f, 1.5f, 1);
    }

    public void OnDrag()
    {
        isSelectMove = false;
        //itemParent.localPosition = new Vector2(itemParent.localPosition.x)
    }
}
