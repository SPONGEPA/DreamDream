using System.Collections.Generic;
using Script.PageState;
using UnityEngine;

namespace Script
{
    /// <summary>
    /// 关卡直启器：跳过「主菜单 → 选择 → 战斗」整条 UI 流程，直接进指定关卡。
    ///
    /// 用法：打开 <c>Assets/Scenes/LevelQuickStart.unity</c>，
    /// 在 Inspector 里把 <see cref="mapName"/> 改成 <c>CockroachesSea</c> 或 <c>Domino</c>，按 Play。
    ///
    /// 它走的是**完整真实管线**（SceneStateController → BattleState →
    /// DreamDreamGame.Initinal/Begin/Update），和正式流程唯一的区别只是省掉了点菜单，
    /// 所以在这里跑通就等于正式流程也跑得通。
    /// </summary>
    public class LevelQuickStart : MonoBehaviour
    {
        [Tooltip("地图名，对应 Resources/Config/MapConfigTable.asset 里的 mapName。")]
        public string mapName = "Domino";

        [Tooltip("角色名，对应 CharacterConfigTable。")]
        public string characterName = "Light";

        [Tooltip("武器名，对应 WeaponConfigTable。")]
        public string weaponName = "ShotGun3";

        [Tooltip("子弹名，对应 BulletConfigTable。")]
        public string bulletName = "NormalBullet";

        [Tooltip("时间缩放，调试长时限关卡时可以调大。")]
        [Range(0.1f, 10f)]
        public float timeScale = 1f;

        private SceneStateController _controller;
        private BattleState _battle;

        private void Awake()
        {
            // BattleState 会加载 BattleState 场景，本物体必须活过场景切换才能继续驱动状态机。
            DontDestroyOnLoad(gameObject);
            Random.InitState((int)System.DateTime.Now.Ticks);
        }

        private void Start()
        {
            Time.timeScale = timeScale;

            Dictionary<string, string> gameInfo = new Dictionary<string, string>
            {
                { "mapname", mapName },
                { "charactername", characterName },
                { "weaponname", weaponName },
                { "bulletname", bulletName },
            };

            _controller = new SceneStateController();
            _battle = new BattleState(_controller, gameInfo);
            _controller.SetState(_battle, "BattleState");

            Debug.Log($"[LevelQuickStart] 直接进入关卡：{mapName}");
        }

        private void Update()
        {
            _controller?.StateUpdate();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
