using UnityEngine;

namespace Script.Map
{
    [DisallowMultipleComponent, AddComponentMenu("Dream/地图镜头表现 Arena Camera View")]
    public sealed class ArenaCameraView : MonoBehaviour
    {
        [InspectorName("最低俯角"), Range(0f, 90f)] public float minimumPitch;
        [InspectorName("前墙渲染器")] public Renderer frontWall;
        [InspectorName("遮挡玩家时隐藏的物件")] public Transform obstacle;
        [InspectorName("避让场外放牌者")] public bool hideOutsideDealer;
        internal Transform OrbitBlocker { get; set; }
        [InspectorName("箱庭取景")] public bool diorama;
        [InspectorName("箱庭局部范围")] public Bounds dioramaBounds;
        [InspectorName("战斗画面占全景比例"), Range(.65f, 1f)] public float battleFraming = .75f;
    }
}
