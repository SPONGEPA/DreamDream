using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    public sealed class ResultView : MonoBehaviour
    {
        [System.Serializable]
        internal sealed class StatRow
        {
            [SerializeField] internal RectTransform Root;
            [SerializeField] internal ResultStat[] Cards;
        }

        [SerializeField] internal Text Mode, Title, Map, Loadout;
        [SerializeField] internal Graphic Star;
        [SerializeField] internal StatRow[] Rows;
        [SerializeField] internal RectTransform SoloActions, RoomActions;
        [SerializeField] internal Button SoloReturn, Replay, RoomReturn, ReturnOnly;
        [SerializeField] internal Text HostHint, GuestHint;

        internal void ShowStats(IReadOnlyList<KeyValuePair<string, string>> values)
        {
            foreach (var row in Rows)
            {
                bool show = values.Count > 0 && row.Cards.Length == values.Count;
                row.Root.gameObject.SetActive(show);
                if (!show) continue;
                for (int i = 0; i < values.Count; i++)
                {
                    row.Cards[i].Title.text = values[i].Key;
                    row.Cards[i].Value.text = values[i].Value;
                }
            }
        }

        internal Button ShowActions(bool online, bool guest, bool replay)
        {
            SoloActions.gameObject.SetActive(replay);
            RoomActions.gameObject.SetActive(online);
            ReturnOnly.gameObject.SetActive(!online && !replay);
            HostHint.gameObject.SetActive(!guest);
            GuestHint.gameObject.SetActive(guest);
            return online ? RoomReturn : replay ? SoloReturn : ReturnOnly;
        }
    }
}
