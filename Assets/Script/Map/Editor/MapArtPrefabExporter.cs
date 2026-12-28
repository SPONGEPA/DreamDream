#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Script.Map
{
    /// <summary>
    /// 把手工搭好的战斗场景打包成「地图美术预制体」，供
    /// <see cref="MapArenaConfig.artPrefabPath"/> 引用。
    ///
    /// 用法：打开一张已经摆好美术的场景（例如 BattleState 1）→ 菜单
    /// Tools/地图/导出当前场景为地图美术预制体 → 存到 Resources 下 →
    /// 把控制台打印的路径填进 MapConfigTable 对应地图的 arena.artPrefabPath。
    /// </summary>
    public static class MapArtPrefabExporter
    {
        /// <summary>这些是运行时由 MapSceneBuilder 生成的，不该打进美术预制体。</summary>
        private static readonly HashSet<string> ExcludedRoots = new HashSet<string>
        {
            "Canvas",
            "EventSystem",
            "BulletPool",
            "GameLoop",
        };

        [MenuItem("Tools/地图/导出当前场景为地图美术预制体")]
        private static void Export()
        {
            Scene scene = SceneManager.GetActiveScene();
            string path = EditorUtility.SaveFilePanelInProject(
                "导出地图美术预制体",
                $"{scene.name}Art",
                "prefab",
                "建议存到 Assets/Resources/Prefab/Map/ 下，否则运行时 Resources.Load 加载不到。",
                "Assets/Resources/Prefab/Map");

            if (string.IsNullOrEmpty(path)) return;

            GameObject holder = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            int count = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (ExcludedRoots.Contains(root.name)) continue;

                GameObject copy = Object.Instantiate(root, holder.transform, true);
                copy.name = root.name;
                count++;
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(holder, path);
            Object.DestroyImmediate(holder);

            if (prefab == null)
            {
                Debug.LogError($"[MapArtPrefabExporter] 导出失败：{path}");
                return;
            }

            Debug.Log($"[MapArtPrefabExporter] 已导出 {count} 个根物体到 {path}。" +
                      $"把 arena.artPrefabPath 填成：{ToResourcesPath(path)}");
        }

        /// <summary>把工程路径转成 Resources.Load 用的相对路径（不含扩展名）。</summary>
        /// <param name="assetPath">形如 Assets/Resources/Prefab/Map/Xxx.prefab</param>
        private static string ToResourcesPath(string assetPath)
        {
            const string marker = "/Resources/";
            int index = assetPath.IndexOf(marker, System.StringComparison.Ordinal);
            if (index < 0) return "（不在 Resources 目录下，运行时加载不到，请挪到 Assets/Resources/ 里）";

            string relative = assetPath.Substring(index + marker.Length);
            return relative.EndsWith(".prefab") ? relative.Substring(0, relative.Length - ".prefab".Length) : relative;
        }
    }
}
#endif
