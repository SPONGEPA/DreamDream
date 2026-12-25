using UnityEngine;
using UnityEngine.SceneManagement;

namespace Script.Map
{
    /// <summary>BattleState 中可编辑的场地实例。引用不依赖层级名称或排列顺序。</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-32000)]
    public sealed class DreamArenaSet : MonoBehaviour
    {
        [SerializeField, InspectorName("多米诺骨牌")] internal GameObject domino;
        [SerializeField, InspectorName("蟑螂海")] internal GameObject cockroachesSea;
        [SerializeField, InspectorName("黑白格")] internal GameObject blackAndWhite;

        private void Awake()
        {
            // 场景可能保存着任意一张预览图。早于场内脚本的 Awake 关掉预览，
            // 等 BattleState 加载完成，由 MapSceneBuilder 启用本局真正选中的图。
            if (Application.isPlaying) ShowOnly(null);
        }

        public static DreamArenaSet FindIn(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var set = root.GetComponentInChildren<DreamArenaSet>();
                if (set != null && set.gameObject.activeInHierarchy) return set;
            }
            return null;
        }

        public GameObject RootFor(string mapName)
        {
            GameObject root = mapName switch
            {
                "Domino" => domino,
                "CockroachesSea" => cockroachesSea,
                "BlackAndWhite" => blackAndWhite,
                _ => null
            };
            return IsInstance(root) ? root : null;
        }

        private bool IsInstance(GameObject root) =>
            root != null && root != gameObject && root.scene == gameObject.scene;

        /// <summary>只切换实例开关，不复位 Transform、子节点或实例覆盖。未绑定的地图走旧场地流程。</summary>
        public GameObject ShowOnly(string mapName)
        {
            GameObject selected = RootFor(mapName);
            foreach (GameObject root in new[] { domino, cockroachesSea, blackAndWhite })
            {
                if (IsInstance(root) && root != selected && root.activeSelf) root.SetActive(false);
            }
            if (selected != null && !selected.activeSelf) selected.SetActive(true);
            return selected;
        }
    }
}
