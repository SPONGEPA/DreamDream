using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DreamNet.EditorTools
{
    internal static class DreamOnlinePlaytest
    {
        private const string StartScene = "Assets/Scenes/StartState.unity";
        private const string PlayMenu = "DreamDream/联机试玩/从原主菜单运行";
        private const string BuildMenu = "DreamDream/联机试玩/构建 Windows 双窗口试玩包";
        private const string RestoreKey = "DreamNet.Playtest.PreviousStartScene";
        private const string PlayerName = "DreamOnline3D";

        [MenuItem(PlayMenu, true)]
        [MenuItem(BuildMenu, true)]
        private static bool CanRun()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                   !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer;
        }

        [InitializeOnLoadMethod]
        private static void RegisterRestore()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) RestoreStartScene();
            };
            EditorApplication.delayCall += RestoreStartScene;
        }

        private static void RestoreStartScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string previous = SessionState.GetString(RestoreKey, "");
            if (previous.Length == 0) return;
            SessionState.EraseString(RestoreKey);
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) != StartScene) return;
            EditorSceneManager.playModeStartScene = previous == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        }

        [MenuItem(PlayMenu, false, 10)]
        private static void Play()
        {
            var start = AssetDatabase.LoadAssetAtPath<SceneAsset>(StartScene);
            if (start == null) throw new InvalidOperationException("缺少原游戏启动场景：" + StartScene);
            var previous = EditorSceneManager.playModeStartScene;
            if (previous != start)
            {
                SessionState.SetString(RestoreKey, previous == null ? "-" : AssetDatabase.GetAssetPath(previous));
                EditorSceneManager.playModeStartScene = start;
                EditorApplication.delayCall += RestoreStartScene;
            }
            Debug.Log("[DreamNet] 从原游戏启动。点 ONLINE → 单人试玩 · 本机陪练，选阵营和地图后开始对局。");
            EditorApplication.EnterPlaymode();
        }

        private static string[] EnabledScenes()
        {
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.enabled) scenes.Add(scene.path);
            foreach (string required in new[] { StartScene, "Assets/Scenes/MainMenuState.unity", "Assets/Scenes/BattleState.unity", "Assets/Scenes/GameOverState.unity" })
                if (!scenes.Contains(required) || AssetDatabase.LoadAssetAtPath<SceneAsset>(required) == null)
                    throw new BuildFailedException("请检查 Build Settings 中的场景是否存在并已勾选：" + required);
            scenes.Remove(StartScene);
            scenes.Insert(0, StartScene);
            return scenes.ToArray();
        }

        private static string BuildId()
        {
            const string format = "yyyyMMdd-HHmmss-fff";
            if (!Application.isBatchMode) return DateTime.Now.ToString(format, CultureInfo.InvariantCulture);
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-dreamBuildId");
            if (index < 0 || index + 1 >= args.Length ||
                !DateTime.TryParseExact(args[index + 1], format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new BuildFailedException("缺少本次构建的有效编号，请使用 BuildOnline3D.cmd。");
            return args[index + 1];
        }

        [MenuItem(BuildMenu, false, 20)]
        public static void Build()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException("此编辑器缺少 Windows x64 构建支持。");
            string[] scenes = EnabledScenes();
            string output = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Builds", "DreamOnline3D", BuildId());
            if (Directory.Exists(output) || File.Exists(output)) throw new BuildFailedException("不会覆盖已有目录：" + output);
            Directory.CreateDirectory(output);
            string player = Path.Combine(output, PlayerName + ".exe");
            Debug.Log("[DreamNet] 构建原游戏 Windows x64 试玩包：" + player);
            var preloaded = PlayerSettings.GetPreloadedAssets();
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = player,
                    target = target,
                    options = BuildOptions.None
                });
            }
            finally
            {
                PlayerSettings.SetPreloadedAssets(preloaded);
            }
            if (report == null || report.summary.result != BuildResult.Succeeded || !File.Exists(player) ||
                !Directory.Exists(Path.Combine(output, PlayerName + "_Data")) || !File.Exists(Path.Combine(output, "UnityPlayer.dll")))
                throw new BuildFailedException("Windows 试玩包未生成完整，请查看 Unity Console：" + output);

            string launcher = Path.Combine(output, "PlayTwo.cmd");
            File.WriteAllLines(launcher, new[]
            {
                "@echo off", "setlocal DisableDelayedExpansion",
                "if not exist \"%~dp0" + PlayerName + ".exe\" goto missing",
                "if not exist \"%~dp0" + PlayerName + "_Data\\globalgamemanagers\" goto missing",
                "if not exist \"%~dp0UnityPlayer.dll\" goto missing",
                "start \"\" \"%~dp0" + PlayerName + ".exe\" -dreamLocalPair 0 -screen-fullscreen 0 -screen-width 800 -screen-height 450 -logFile \"%~dp0Window1.log\"",
                "exit /b %errorlevel%",
                ":missing", "echo Keep PlayTwo.cmd with the complete Unity build.", "pause", "exit /b 1"
            }, Encoding.ASCII);
            Debug.Log("[DreamNet] 双击 PlayTwo.cmd 自动配对 → 各选阵营 → 左窗选图 → 右窗准备 → 左窗开始：" + launcher);
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(launcher);
        }
    }
}
