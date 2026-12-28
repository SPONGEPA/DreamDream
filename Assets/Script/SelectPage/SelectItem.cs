using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SelectItem : MonoBehaviour
{
    //[Tooltip("图片")]
    //[SerializeField] private Image image;
    [Tooltip("图片索引")]
    [SerializeField] private string sprite;
    [Tooltip("名称")]
    [SerializeField] private String name;
    [Tooltip("画布组")]
    [SerializeField] private CanvasGroup canvasGroup;


    public int itemIndex;

    public int infoIndex; //信息索引

    public string description;

    private SelectList _selectList; //无线滚动选择列表
    public RectTransform rectTransform;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    public void SetInfo(string sprite,string name, string description, int infoIndex, SelectList selectList)
    {
        //image.sprite = sprite;
        this.sprite = sprite;
        if (transform.childCount > 0)
        {
            Image image = transform.GetChild(0).GetComponent<Image>();
            if (image != null)
            {
                image.sprite = Resources.Load("UI/SelectPage/" + sprite, typeof(Sprite)) as Sprite;
            }
        }
        this.name = name;
        this.description = description;
        this.infoIndex = infoIndex;
        this._selectList = selectList;
    }

    public void SetAlpha(float Alpha)
    {
        if (canvasGroup == null)
        {
            return;
        }

        canvasGroup.alpha = Alpha;
    }
}
