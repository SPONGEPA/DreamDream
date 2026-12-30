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

        private Vector3 markerScale;
        private bool current;
        private Coroutine pulse;

        private void OnDisable()
        {
            current = false;
            ResetMarker();
        }

        private void ResetMarker()
        {
            if (pulse == null) return;
            StopCoroutine(pulse);
            pulse = null;
            Marker.transform.localScale = markerScale;
        }

        private System.Collections.IEnumerator PopMarker()
        {
            var marker = Marker.transform;
            markerScale = marker.localScale;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < .15f)
            {
                float t = (Time.unscaledTime - start) / .15f;
                float scale = t < .6f ? Mathf.SmoothStep(.72f, 1.12f, t / .6f) : Mathf.SmoothStep(1.12f, 1, (t - .6f) / .4f);
                marker.localScale = markerScale * scale;
                yield return null;
            }
            marker.localScale = markerScale;
            pulse = null;
        }

        internal void Highlight(bool selected, bool active)
        {
            bool next = selected && active;
            ActiveFrame.SetActive(next);
            SavedFrame.SetActive(selected && !active);
            Marker.SetActive(selected);
            if (Status != null) Status.gameObject.SetActive(selected);
            if (Number != null) Number.gameObject.SetActive(!selected);
            if (current == next) return;
            current = next;
            ResetMarker();
            if (current && isActiveAndEnabled) pulse = StartCoroutine(PopMarker());
        }
    }
}
