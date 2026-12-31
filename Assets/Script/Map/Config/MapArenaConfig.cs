using System;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 场地布局配置（数据驱动关卡的第二半）。
    ///
    /// <see cref="MapConfig"/> 描述「规则与数值」，本类描述「场地长什么样」。
    /// 战斗开局时由 <see cref="MapSceneBuilder"/> 按这里的数值从零生成
    /// 美术场景 / 地板 / 围墙 / 出生点 / 刷怪点 / HUD / 摄像机 / 灯光，
    /// 因此战斗场景资产可以是**完全空的**，不需要美术预先摆好任何物体。
    ///
    /// 每张地图的专属美术走 <see cref="artPrefabPath"/>：预制体里已经摆好的
    /// 定位点（player1position / dreamerposition / CockroachesPosition 等）会被复用，
    /// 缺哪个才由本配置补生成。
    /// </summary>
    [Serializable]
    public class MapArenaConfig
    {
        [Header("场景美术")]
        [Tooltip("地图美术预制体路径（Resources 相对路径，不含扩展名）。填了就在开局实例化，用来替代白盒场地；留空则只生成白盒。")]
        public string artPrefabPath = "";

        [Tooltip("美术预制体的生成位置。")]
        public Vector3 artPrefabPosition = Vector3.zero;

        [Tooltip("美术预制体绕 Y 轴的旋转角度。")]
        public float artPrefabRotationY = 0f;

        [Tooltip("美术预制体的整体缩放。")]
        public float artPrefabScale = 1f;

        [Tooltip("是否生成白盒地板与围墙。美术预制体自带地面/围墙时关掉（它们必须自己带 land / wall 标签与层）。")]
        public bool buildWhiteBoxField = true;

        [Header("环境")]
        [Tooltip("天空盒材质路径（Resources 相对路径）。留空则保持场景默认。")]
        public string skyboxMaterialPath = "";

        [Tooltip("环境光颜色。")]
        public Color ambientColor = new Color(0.35f, 0.37f, 0.42f, 1f);

        [Tooltip("是否生成默认平行光。美术预制体自带灯光时会自动跳过，无需手动关。")]
        public bool buildLight = true;

        [Tooltip("平行光颜色。")]
        public Color lightColor = Color.white;

        [Tooltip("平行光强度。")]
        public float lightIntensity = 1.1f;

        [Tooltip("平行光角度（欧拉角）。")]
        public Vector3 lightRotation = new Vector3(50f, -30f, 0f);

        [Header("场地")]
        [Tooltip("地面边长（正方形）。")]
        public float fieldSize = 40f;

        [Tooltip("围墙高度。围墙会自动设为 Wall 层，子弹反弹射线才打得到。")]
        public float wallHeight = 6f;

        [Tooltip("围墙厚度。")]
        public float wallThickness = 1f;

        [Tooltip("地面颜色。")]
        public Color groundColor = new Color(0.26f, 0.26f, 0.3f, 1f);

        [Tooltip("围墙颜色。")]
        public Color wallColor = new Color(0.55f, 0.55f, 0.62f, 1f);

        [Header("出生点")]
        [Tooltip("玩家出生点数量，会生成 player1position…playerNposition。")]
        public int playerNum = 1;

        [Tooltip("玩家出生点距场地中心的距离。")]
        public float playerSpawnDistance = 10f;

        [Tooltip("Boss 出生点坐标。")]
        public Vector3 dreamerSpawnPosition = new Vector3(0f, 2.9f, 10f);

        [Tooltip("Boss 射击站位坐标（DreamerAIMoveToShotPosition 会朝这里移动）。")]
        public Vector3 dreamerShotPosition = new Vector3(0f, 2.9f, 10f);

        [Header("刷怪点")]
        [Tooltip("刷怪点数量，绕场地中心均匀排布，挂在 CockroachesPosition 下。")]
        public int enemySpawnPointNum = 6;

        [Tooltip("刷怪点环半径。")]
        public float enemySpawnRadius = 14f;

        public enum CameraMode
        {
            [InspectorName("俯视 · Top Down")] TopDown,
            [InspectorName("第三人称 · Third Person")] ThirdPerson
        }

        [Serializable]
        public sealed class OrbitSettings
        {
            [Range(4f, 18f)] public float distance = 8f;
            [Range(-89f, 89f)] public float pitch = 30f;
            [Tooltip("抬头极限。0 为平视，负值向上看。")]
            [Range(-89f, 89f)] public float minPitch = 18f;
            [Tooltip("低头极限。正值向下看。")]
            [Range(-89f, 89f)] public float maxPitch = 60f;

            public float ClampPitch(float angle)
            {
                float a = float.IsNaN(minPitch) ? 18f : Mathf.Clamp(minPitch, -89f, 89f);
                float b = float.IsNaN(maxPitch) ? 60f : Mathf.Clamp(maxPitch, -89f, 89f);
                return Mathf.Clamp(float.IsNaN(angle) ? 30f : angle, Mathf.Min(a, b), Mathf.Max(a, b));
            }

            [Range(-180f, 180f)] public float yaw;
            [InspectorName("开场朝向做梦人")] public bool faceDreamerOnStart;
            [InspectorName("镜头限制在场地内")] public bool confineToArena;
            [Range(45f, 85f)] public float fieldOfView = 60f;
            [Range(0.5f, 2f)] public float targetHeight = 1.2f;
            [Range(0.01f, 0.5f)] public float smoothTime = 0.12f;
            [Range(0.03f, 0.6f)] public float sensitivity = 0.18f;
            public bool avoidObstacles = true;
            [Range(0.05f, 0.6f)] public float collisionRadius = 0.25f;
        }

        [Header("摄像机")]
        public CameraMode cameraMode;
        public OrbitSettings thirdPerson = new OrbitSettings();

        [Tooltip("俯视模式：摄像机相对玩家的跟随偏移。")]
        public Vector3 cameraOffset = new Vector3(0f, 22f, -14f);

        [Tooltip("摄像机俯视角度。")]
        public float cameraPitch = 58f;

        [Header("其它")]
        [HideInInspector]
        public bool buildDifficultyButtons = true;
    }
}
