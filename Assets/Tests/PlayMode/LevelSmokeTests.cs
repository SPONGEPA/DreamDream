using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Script;
using Script.Map.Domino;
using Script.PageState;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    /// <summary>
    /// 两个关卡的 PlayMode 冒烟测试：走**完整真实管线**
    /// （SceneStateController → BattleState → DreamDreamGame.Initinal/Begin/Update），
    /// 验证关卡能从开局一路跑到结算，而不是只测某个孤立的纯逻辑类。
    ///
    /// 本文件放在 Assets/Tests 下且**不带 asmdef**，因此编译进预定义程序集
    /// （Assembly-CSharp），才能访问 <c>BattleState</c> / <c>DreamDreamGame</c> 这些
    /// 同样在预定义程序集里的类型——asmdef 是无法引用 Assembly-CSharp 的。
    /// 外面套 <c>#if UNITY_INCLUDE_TESTS</c> 保证正式打包时不会把 NUnit 带进去。
    /// </summary>
    public class LevelSmokeTests
    {
        /// <summary>把结算拦下来只记录胜者，避免测试里去切 GameOverState 场景。</summary>
        private class RecordingBattleState : BattleState
        {
            public int Winner = -1;

            public RecordingBattleState(SceneStateController controller, Dictionary<string, string> gameInfo)
                : base(controller, gameInfo)
            {
            }

            public override void ChangeToGameOverState(int winnerRace)
            {
                Winner = winnerRace;
            }
        }

        private float _originalTimeScale;
        private float _originalMaxDelta;

        [SetUp]
        public void SetUp()
        {
            _originalTimeScale = Time.timeScale;
            _originalMaxDelta = Time.maximumDeltaTime;

            // 关卡有 240 秒时限，实时跑完不现实。加速时间轴 + 放开单帧步长上限，
            // 让 batchmode 下每一帧推进 0.1 秒逻辑时间。
            Time.timeScale = 8f;
            Time.maximumDeltaTime = 0.1f;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _originalTimeScale;
            Time.maximumDeltaTime = _originalMaxDelta;
            DreamDreamGame.Active?.Release();
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "BattleState")
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenuState");
        }

        private static IEnumerator WaitForDomino(SceneStateController controller, DominoRuleHandler handler)
        {
            Assert.IsNotNull(handler, "本局应创建多米诺规则处理器");
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (DominoRuleHandler.Current != handler && Time.realtimeSinceStartupAsDouble < deadline)
            {
                controller.StateUpdate();
                yield return null;
            }
            Assert.AreSame(handler, DominoRuleHandler.Current, "场景应已启用本局的多米诺规则处理器");
        }

        private static Dictionary<string, string> GameInfo(string mapName)
        {
            return new Dictionary<string, string>
            {
                { "mapname", mapName },
                { "charactername", "Light" },
                { "weaponname", "ShotGun3" },
                { "bulletname", "NormalBullet" },
            };
        }

        [UnityTest]
        public IEnumerator 蟑螂海关卡能从开局跑到结算()
        {
            SceneStateController controller = new SceneStateController();
            RecordingBattleState battle = new RecordingBattleState(controller, GameInfo("CockroachesSea"));
            controller.SetState(battle, "BattleState");

            bool sawCockroach = false;
            int frames = 0;

            while (battle.Winner < 0 && frames < 20000)
            {
                controller.StateUpdate();
                frames++;

                if (!sawCockroach && Object.FindObjectOfType<Script.Map.Cockroach>() != null)
                {
                    sawCockroach = true;
                }

                yield return null;
            }

            Assert.IsTrue(sawCockroach, "蟑螂海应当至少刷出过一只蟑螂");
            Assert.GreaterOrEqual(battle.Winner, 0,
                $"关卡应当在 {frames} 帧内产生结算结果，实际一直没有结束");
            Debug.Log($"[LevelSmokeTests] 蟑螂海结算：winner={battle.Winner}，耗时 {frames} 帧");
        }

        [UnityTest]
        public IEnumerator 多米诺关卡能铺牌并在链条连通后判定天使胜利()
        {
            SceneStateController controller = new SceneStateController();
            RecordingBattleState battle = new RecordingBattleState(controller, GameInfo("Domino"));
            controller.SetState(battle, "BattleState");

            var handler = DreamDreamGame.Active?.Rules as DominoRuleHandler;
            yield return WaitForDomino(controller, handler);

            Assert.IsNotNull(handler.FinalPiece, "开局场上必须有且只有最终牌 T");
            Assert.AreEqual(DominoSpec.FinalWeight, handler.FinalPiece.Weight, 0.01f);

            // 至少要有一条可行路线，否则做梦人根本铺不了牌。
            int feasible = 0;
            foreach (DominoRouteRuntime route in handler.Dreamer.Routes)
            {
                if (route.Feasible) feasible++;
            }

            Assert.Greater(feasible, 0, "默认生成的路线里至少要有一条可行");

            // 只验证「天使能赢」这条主线：关掉恶魔 AI，并把放牌节奏调快。
            DominoRival rival = Object.FindObjectOfType<DominoRival>();
            if (rival != null) rival.enabled = false;

            handler.placeInterval = 0.35f;
            handler.Dreamer.placeInterval = 0.35f;

            var grip = handler.Dreamer.transform.Find("GripTarget");
            Assert.IsNotNull(grip);
            var home = grip.position;
            bool reached = false;
            int frames = 0;
            while (battle.Winner < 0 && frames < 20000)
            {
                int before = handler.Dreamer.PlacedCount;
                controller.StateUpdate();
                if (!reached && handler.Dreamer.PlacedCount > before)
                {
                    var piece = handler.StandingPieces[handler.StandingPieces.Count - 1];
                    Assert.Less(Vector3.Distance(grip.position, piece.transform.position + Vector3.up * piece.Height), .01f);
                    Assert.Greater(Vector3.Distance(grip.position, home), 1f);
                    reached = true;
                }
                frames++;
                yield return null;
            }

            Assert.IsTrue(reached, "手指应在出牌帧到达牌顶");
            Assert.Greater(handler.Dreamer.PlacedCount, 0, "做梦人应当放下过骨牌");
            Assert.AreEqual(1, battle.Winner,
                $"链条连通后应当判定梦天使胜利（放牌 {handler.Dreamer.PlacedCount} 张，" +
                $"剩余时间 {handler.RemainTime:F1}s，连通={handler.ChainConnected}）");
            Debug.Log($"[LevelSmokeTests] 多米诺结算：winner={battle.Winner}，" +
                      $"放牌 {handler.Dreamer.PlacedCount} 张，耗时 {frames} 帧");
        }

        [UnityTest]
        public IEnumerator 多米诺关卡时间耗尽时判定恶魔胜利()
        {
            SceneStateController controller = new SceneStateController();
            RecordingBattleState battle = new RecordingBattleState(controller, GameInfo("Domino"));
            controller.SetState(battle, "BattleState");

            var handler = DreamDreamGame.Active?.Rules as DominoRuleHandler;
            yield return WaitForDomino(controller, handler);

            handler.demonWinOnTimeout = true;
            handler.Dreamer.placeInterval = 9999f;
            handler.SetRemainTime(12f);

            int frames = 0;
            while (battle.Winner < 0 && frames < 20000)
            {
                controller.StateUpdate();
                frames++;
                yield return null;
            }

            Assert.AreEqual(2, battle.Winner, "链条没连通且时间耗尽时应当判定梦恶魔胜利");
        }
    }
}
