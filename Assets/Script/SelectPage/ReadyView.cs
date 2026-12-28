using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    internal sealed class ReadyView : MonoBehaviour
    {
        [SerializeField] internal ReadyCard role, equipment, map;
        [SerializeField] internal Button back, start, angel, demon;
        [SerializeField] internal GameObject angelMark, demonMark;
        [SerializeField] internal Text guide;
        [SerializeField] internal GameObject startFocus;
    }
}
