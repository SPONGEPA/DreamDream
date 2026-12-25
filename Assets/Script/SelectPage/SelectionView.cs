using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [DisallowMultipleComponent]
    internal sealed class SelectionView : MonoBehaviour
    {
        [SerializeField] internal SelectionLayout Normal, Compact;
        [SerializeField] internal Button Back, Confirm;
        [SerializeField] internal Button[] DifficultyButtons;
        [SerializeField] internal Text Seat, Keys, SingleKeys, NoOptions;

        internal void Show(ChoiceRow[] rows, int active, bool compact, bool canConfirm)
        {
            Normal.gameObject.SetActive(!compact);
            Compact.gameObject.SetActive(compact);
            (compact ? Compact : Normal).Show(rows, active);

            Confirm.interactable = canConfirm;
            bool single = rows.Length == 1 && rows[0].Items.Count == 1;
            Keys.gameObject.SetActive(canConfirm && !single);
            if (SingleKeys != null) SingleKeys.gameObject.SetActive(canConfirm && single);
            NoOptions.gameObject.SetActive(!canConfirm);
        }
    }
}
