using UnityEngine;

namespace Script.Map
{
    [CreateAssetMenu(menuName = "Dream/对局镜头", fileName = "BattleCameraSettings")]
    public sealed class BattleCameraSettings : ScriptableObject
    {
        public const string ResourcePath = "Config/BattleCameraSettings";

        [Header("对局取景")]
        [InspectorName("距离倍率"), Range(0.25f, 1f), Tooltip("相对各地图原镜头的距离。越小越近，小地图还受取景上限约束。")]
        public float distanceScale = 0.55f;
        [InspectorName("最大取景占比"), Range(0.5f, 1f), Tooltip("画面宽、高最多占场地的比例。调小可让小地图的角色更大，跟随距离更长。")]
        public float maxCoverage = 0.76f;
        [InspectorName("跟随缓动（秒）"), Range(0.025f, 0.4f)]
        public float smoothTime = 0.14f;

        [Header("本机受击")]
        [InspectorName("轻震幅度"), Range(0f, 0.015f), Tooltip("相对画面高度的位移量，0 表示关闭。")]
        public float hitStrength = 0.005f;
        [InspectorName("衰减时间（秒）"), Range(0.05f, 0.35f)]
        public float hitDuration = 0.14f;
    }
}
