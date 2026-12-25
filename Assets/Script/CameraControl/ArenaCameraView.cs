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
    }
}
