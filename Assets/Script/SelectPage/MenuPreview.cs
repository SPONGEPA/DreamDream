using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    internal sealed class MenuPreview : MonoBehaviour
    {
        [SerializeField, Tooltip("按当前选项切换图案和图片。取消后，保留手动设置的预览。")]
        private bool followSelection = true;
        [SerializeField] internal DreamArt motif;
        [SerializeField] internal Image icon;
        [SerializeField] internal DreamArt star;
        [SerializeField] private GameObject characterStand;
        [SerializeField] private GameObject characterGlow;

        internal void Show(MenuOption item, bool demon = false)
        {
            if (!followSelection) return;
            gameObject.SetActive(item != null);
            if (item == null) return;
            if (motif.MotifId != item.Icon)
            {
                motif.MotifId = item.Icon;
                motif.SetVerticesDirty();
            }
            icon.sprite = demon && item.Key == "Light" ? MenuOption.Illustration("Dusk") : item.IconSprite;
            icon.gameObject.SetActive(icon.sprite != null);
            bool character = icon.sprite != null && (item.Key == "Light" || item.Key == "Gale");
            if (characterStand != null) characterStand.SetActive(character);
            if (characterGlow != null) characterGlow.SetActive(character);
            motif.gameObject.SetActive(icon.sprite == null);
            bool fallback = item.Icon == Motif.Orbit && icon.sprite == null;
            star.gameObject.SetActive(fallback);
            if (fallback) star.color = item.Id == 11 ? MenuPage.Pink : item.Id == 12 ? MenuPage.Blue :
                item.Id == 13 ? MenuPage.Tint(0xC4ABFF) : MenuPage.White;
        }
    }
}
