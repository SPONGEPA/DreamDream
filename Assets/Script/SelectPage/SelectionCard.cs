using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [DisallowMultipleComponent]
    internal sealed class SelectionCard : MonoBehaviour
    {
        [SerializeField] internal Button Button;
        [SerializeField] internal GameObject ActiveFrame, SavedFrame, Marker;
        [SerializeField] internal Text Status, Number;

        // These are the authored face of the card, not dynamic preview fields.
        [SerializeField] internal Text Title, Tag, Rule;
        [SerializeField] internal MenuPreview Artwork;
        [SerializeField] internal int ItemId;
        [SerializeField] internal string ItemKey;
        [SerializeField, HideInInspector] internal string OriginalTitle;
        [SerializeField, HideInInspector] internal Sprite OriginalSprite;

        internal bool Matches(MenuOption item) => ItemId == item.Id && ItemKey == item.Key &&
            OriginalTitle == item.Title && OriginalSprite == item.IconSprite;

        internal void Highlight(bool selected, bool active)
        {
            ActiveFrame.SetActive(selected && active);
            SavedFrame.SetActive(selected && !active);
            Marker.SetActive(selected);
            if (Status != null) Status.gameObject.SetActive(selected);
            if (Number != null) Number.gameObject.SetActive(!selected);
        }
    }
}
