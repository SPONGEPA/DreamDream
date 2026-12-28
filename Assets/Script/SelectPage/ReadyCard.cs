using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    internal sealed class ReadyCard : MonoBehaviour
    {
        [SerializeField] internal Button button;
        [SerializeField] internal MenuPreview preview;
        [SerializeField] internal Text category, value, details;
        [SerializeField] internal GameObject focus;

        internal void Show(MenuOption item, string subtitle)
        {
            preview.Show(item);
            value.text = item?.Title ?? "暂无可选项";
            details.text = subtitle ?? "";
        }
    }
}
