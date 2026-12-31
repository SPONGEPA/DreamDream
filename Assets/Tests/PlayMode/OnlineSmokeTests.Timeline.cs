using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DreamNet;
using NUnit.Framework;
using Script;
using Script.Charactor.Pattern;
using Script.Dreamer;
using Script.Map.BlackAndWhite;
using Script.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        private static PatternAreaView[] ActiveWarnings() => Object.FindObjectsOfType<PatternAreaView>()
            .OrderBy(v => v.State.Id).ToArray();

        private static System.Action<float> BattleClock(PatternRuntime runtime)
        {
            var tick = typeof(PatternRuntime).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);
            return (System.Action<float>)tick.CreateDelegate(typeof(System.Action<float>), runtime);
        }

        [Test]
        public void PatternLayerAnchorsAndDefaults()
        {
            var layer = new EmitLayer { shape = EmitShape.Line, count = 3 };
            Assert.AreEqual(EmitLayerType.Projectile, layer.layerType);
            Assert.AreEqual(1, layer.warningCount);
            Assert.AreEqual(0.2f, layer.warningInterval);
            var legacy = JsonUtility.FromJson<EmitLayer>("{\"shape\":5,\"anchor\":1,\"count\":8,\"warningSeconds\":1.6}");
            Assert.IsTrue(legacy.IsWarning && legacy.UsesPlayers);
            Assert.AreEqual(1, legacy.WarningCount);
            Assert.AreEqual(0.2f, legacy.warningInterval);
            Assert.AreEqual(1.6f, legacy.warningSeconds);
            var data = ScriptableObject.CreateInstance<BulletPatternData>();
            try
            {
                data.layers.Add(layer);
                data.layers.Add(new EmitLayer { shape = EmitShape.Single });
                Assert.AreEqual(4, data.GetShotCountPerWave());
                layer.layerType = EmitLayerType.WarningAttack;
                layer.warningCount = 3;
                var shots = new List<BulletShot>();
                var areas = new List<PatternArea>();
                var players = new[] { new Vector3(1, 3, 2), new Vector3(-2, 4, -1) };
                var origin = new Vector3(10, 1, 2);
                var rotation = Quaternion.Euler(0, 90, 0);
                var field = new Rect(-12, -6, 24, 16);
                void Preview(int seed)
                {
                    areas.Clear();
                    shots.Clear();
                    data.GenerateWave(origin, rotation, 2, players, shots, areas, seed, field);
                    Assert.AreEqual(1, shots.Count);
                    Assert.AreEqual(1, data.GetShotCountPerWave());
                }
                Preview(0);
                Assert.AreEqual(6, areas.Count);
                Assert.AreEqual(new Vector3(1, 1, 2), areas[0].Center);
                Assert.AreEqual(new Vector3(-2, 1, -1), areas[3].Center);
                Assert.AreEqual(0.2f, areas[3].StartDelay, 0.00001f);
                Assert.AreEqual(0.4f, areas[4].StartDelay, 0.00001f);
                layer.warningAnchor = WarningAnchor.Fixed;
                layer.fixedPosition = new Vector3(2f, 0.1f, 4f);
                layer.originOffset = Vector3.forward;
                Preview(3);
                Assert.IsFalse(data.UsesPlayers);
                Assert.AreEqual(3, areas.Count);
                Assert.Less(Vector3.Distance(new Vector3(3, 0.1f, 4), areas[1].Center), 0.0001f);
                layer.relativeToEmitter = true;
                Preview(3);
                Assert.Less(Vector3.Distance(origin + rotation * (layer.fixedPosition + layer.originOffset), areas[0].Center), 0.0001f);
                var center = areas[0].Center;
                layer.randomOffsetRadius = 1.75f;
                layer.warningCount = 24;
                Preview(3);
                Assert.IsTrue(areas.All(a => a.Center.y == center.y && Vector3.Distance(a.Center, center) <= 1.75001f));
                var preview = areas.Select(a => a.Center).ToArray();
                Assert.AreEqual(24, preview.Distinct().Count());
                Preview(3);
                CollectionAssert.AreEqual(preview, areas.Select(a => a.Center).ToArray(), "重绘不改变随机结果");
                Preview(4);
                Assert.AreNotEqual(preview[0], areas[0].Center);
                layer.warningAnchor = WarningAnchor.Random;
                layer.areaRadius = 2f;
                layer.originOffset = Vector3.zero;
                layer.randomBounds = new Rect(10, 8, 1, 1);
                Preview(0);
                Assert.IsTrue(areas.All(a => Mathf.Abs(a.Center.x) <= 10 && Mathf.Abs(a.Center.z - 2) <= 6));
                layer.useMapBounds = false;
                Preview(0);
                Assert.IsTrue(areas.All(a => a.Center == new Vector3(10.5f, 1, 8.5f)), "范围窄于直径时回到中心");
                var saved = JsonUtility.FromJson<EmitLayer>(JsonUtility.ToJson(layer));
                Assert.AreEqual(WarningAnchor.Random, saved.warningAnchor);
                Assert.AreEqual(24, saved.warningCount);
                Assert.AreEqual(1.75f, saved.randomOffsetRadius);
                saved.layerType = EmitLayerType.Projectile;
                Assert.AreEqual(EmitShape.Line, saved.shape);
                Assert.AreEqual(3, saved.GetShotCount());
            }
            finally { Object.Destroy(data); }
        }

        [UnityTest]
        public IEnumerator WarningBurstsUseBattleClock()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var tick = BattleClock(game.Patterns);
            var actors = game.GetCharacters();
            var template = ScriptableObject.CreateInstance<BulletPatternData>();
            var layer = new EmitLayer
            {
                layerType = EmitLayerType.WarningAttack, warningCount = 3, warningSeconds = 0.75f,
                areaRadius = 1.1f, areaDamage = 3
            };
            template.layers.Add(layer);
            try
            {
                void MoveTo(float x)
                {
                    foreach (var actor in actors)
                    {
                        var p = new Vector3(x, actor.transform.position.y, 1f);
                        actor.transform.position = p;
                        actor.GetComponent<Rigidbody>().position = p;
                    }
                }
                var first = actors[0];
                int hp = first.GetHP();
                MoveTo(-5);
                game.Patterns.Emit(template, Vector3.zero, Quaternion.identity, 0, 0);
                var pair = ActiveWarnings();
                Assert.AreEqual(2, pair.Length);
                Assert.IsTrue(pair.All(v => v.State.X == -5 && v.warning.activeSelf && v.State.WarningEffect == 0));
                tick(0f);
                Assert.AreEqual(0.75f, pair[0].State.Remaining);
                MoveTo(0);
                tick(0.19f);
                Assert.AreEqual(2, ActiveWarnings().Length);
                tick(0.01f);
                var four = ActiveWarnings();
                Assert.AreEqual(4, four.Length);
                Assert.IsTrue(four.Take(2).All(v => v.State.X == -5) && four.Skip(2).All(v => v.State.X == 0));
                MoveTo(5);
                tick(0.2f);
                var six = ActiveWarnings();
                Assert.AreEqual(6, six.Length);
                Assert.IsTrue(six.Skip(4).All(v => v.State.X == 5));
                Assert.AreEqual(0.35f, six[0].State.Remaining, 0.001f);
                tick(0.56f);
                Assert.AreEqual(hp, first.GetHP(), "离开前两次已锁定的位置");
                tick(0.2f);
                Assert.AreEqual(hp - 3, first.GetHP(), "同次重叠不重复结算");
                tick(0.3f);
                Assert.IsEmpty(ActiveWarnings());
                layer.warningAnchor = WarningAnchor.Fixed;
                layer.fixedPosition = new Vector3(5, 0, 1);
                layer.warningCount = 2;
                layer.warningInterval = 0f;
                game.Patterns.Emit(template, Vector3.zero, Quaternion.identity, 1, 0);
                Assert.AreEqual(2, ActiveWarnings().Length);
                tick(0.76f);
                Assert.AreEqual(hp - 9, first.GetHP(), "不同次预警独立结算");
                tick(0.3f);
                layer.warningInterval = 0.2f;
                layer.warningCount = 4;
                layer.areaDamage = 0;
                game.Patterns.Emit(template, Vector3.zero, Quaternion.identity, 2, 0);
                tick(0.62f);
                Assert.AreEqual(4, ActiveWarnings().Length, "一次更新跨过多个间隔仍会显示所有预警");
                game.Patterns.Emit(template, Vector3.zero, Quaternion.identity, 3, 0);
                game.GameOver(-1);
                tick(1f);
                Assert.IsEmpty(ActiveWarnings(), "结算后清空当前预警及未开始的后续预警");
            }
            finally { Object.Destroy(template); }
        }

        [UnityTest]
        public IEnumerator TimelinePlaybackAndSeeking()
        {
            yield return StartTileDuel();
            UseFixedTimeline();
            var game = DreamDreamGame.Active;
            var boss = Object.FindObjectOfType<PatternDreamer>();
            var director = boss.director;
            var timeline = (TimelineAsset)director.playableAsset;
            var track = timeline.GetOutputTracks().OfType<BulletPatternTrack>().Single();
            Assert.AreSame(boss.transform, director.GetGenericBinding(track));
            Assert.AreSame(boss.GetComponent<Animator>(), director.GetGenericBinding(timeline.GetOutputTracks().OfType<AnimationTrack>().Single()));
            var clips = track.GetClips().OrderBy(c => c.start).Select(c => ((BulletPatternClip)c.asset).pattern).ToArray();
            Assert.IsTrue(clips.All(pattern => pattern != null));
            var roll = Resources.Load<BulletPatternData>("BulletPatterns/PlasterRoll");
            Assert.IsNotNull(roll);
            Assert.AreEqual(3, clips.Count(pattern => pattern == roll));
            var original = clips.Where(pattern => pattern != roll).ToArray();
            CollectionAssert.AreEquivalent(boss.patterns, original, "保留全部原有弹幕模板");
            Assert.AreSame(Resources.Load<BulletPatternData>("BulletPatterns/Moonfall"), original[0]);
            Assert.AreEqual(5, original[0].waveCount);
            yield return Until(() => director.state == PlayState.Playing && director.time > 0, "做梦人随对局开始");
            director.time = 6.1d;
            director.Evaluate();
            director.Evaluate();
            director.time = 3.77d;
            director.Evaluate();
            Assert.IsEmpty(ActiveWarnings(), "拖动播放头不触发预警");
            float low = boss.sleeper.localPosition.y;
            director.playableGraph.Evaluate(0.24f);
            Assert.Greater(boss.sleeper.localPosition.y, low + 0.18f, "首次预警时动画达到峰值");
            var pair = ActiveWarnings();
            Assert.AreEqual(2, pair.Length);
            double at = director.time;
            director.Evaluate();
            director.playableGraph.Evaluate(0f);
            Assert.AreEqual(2, ActiveWarnings().Length, "同一位置重复采样不重复触发");
            float scale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                float remaining = pair[0].State.Remaining;
                double until = Time.realtimeSinceStartupAsDouble + 0.12d;
                yield return Until(() => Time.realtimeSinceStartupAsDouble >= until, "暂停时预警和动画一同冻结");
                Assert.AreEqual(remaining, pair[0].State.Remaining);
                Assert.AreEqual(at, director.time, 0.0001d);
            }
            finally { Time.timeScale = scale; }
            yield return null;
            director.Pause();
            controller.StateUpdate();
            Assert.AreEqual(at, director.time, 0.0001d);
            director.Resume();
            director.playableGraph.Evaluate(2.1f);
            Assert.AreEqual(6, ActiveWarnings().Length, "跨两波时每波各触发一次");
            director.time = 11.95d;
            director.Evaluate();
            Assert.AreEqual(6, ActiveWarnings().Length);
            director.playableGraph.Evaluate(1.15f);
            Assert.AreEqual(16, game.ActiveBullets.Keys.Count(b => b.GetBelong() == 0), "整段跨过短片段仍触发");
            director.Evaluate();
            director.Stop();
            director.time = 0d;
            director.Play();
            director.Evaluate();
            Assert.AreEqual(0d, director.time, 0.0001d);
            Assert.AreEqual(6, ActiveWarnings().Length, "起点取样不提前触发第四秒的预警");
            director.playableGraph.Evaluate(4.1f);
            Assert.AreEqual(4.1d, director.time, 0.0001d);
            Assert.AreEqual(10, ActiveWarnings().Length, "重播跨过滚石和首波落月，各新增两处预警");
            Assert.AreEqual(2, game.ActiveBullets.Keys.Count(b => b.GetBulletName() == "PlasterRoll"));
            game.GameOver(-1);
            Assert.IsTrue(director == null || !director.playableGraph.IsValid());
            Assert.IsEmpty(ActiveWarnings());
        }

        [UnityTest]
        public IEnumerator TimelineLoopAndPendingWarnings()
        {
            yield return StartTileDuel();
            var runtime = DreamDreamGame.Active.Patterns;
            var tick = BattleClock(runtime);
            var go = new GameObject("Timeline test origin");
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            var data = ScriptableObject.CreateInstance<BulletPatternData>();
            var track = timeline.CreateTrack<BulletPatternTrack>();
            var clip = track.CreateClip<BulletPatternClip>();
            try
            {
                var director = go.AddComponent<PlayableDirector>();
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                director.extrapolationMode = DirectorWrapMode.Loop;
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 1d;
                var layer = new EmitLayer
                {
                    layerType = EmitLayerType.WarningAttack, warningAnchor = WarningAnchor.Fixed,
                    relativeToEmitter = true, areaDamage = 0, warningSeconds = 5f
                };
                data.layers.Add(layer);
                data.loop = true;
                data.waveCount = 2;
                data.fireRate = 10f;
                ((BulletPatternClip)clip.asset).pattern = data;
                clip.start = 0d;
                clip.duration = 0.26d;
                go.transform.position = new Vector3(3, 0, 5);
                director.playableAsset = timeline;
                director.SetGenericBinding(track, go.transform);
                director.Play();
                director.playableGraph.Evaluate(0.03f);
                Assert.AreEqual(1, ActiveWarnings().Length, "零秒起点不能漏掉");
                director.playableGraph.Evaluate(0.55f);
                Assert.AreEqual(3, ActiveWarnings().Length, "模板在片段内循环，在片段末尾截断");
                director.playableGraph.Evaluate(0.48f);
                Assert.AreEqual(4, ActiveWarnings().Length, "时间轴循环时零点只出现一次");
                Assert.IsTrue(ActiveWarnings().All(v => v.transform.position == go.transform.position));
                director.Stop();
                data.loop = false;
                data.waveCount = 1;
                data.delay = 0.05f;
                layer.warningCount = 3;
                director.time = 0d;
                director.Play();
                director.Evaluate();
                director.playableGraph.Evaluate(0.03f);
                Assert.AreEqual(0.03d, director.time, 0.0001d);
                Assert.AreEqual(4, ActiveWarnings().Length, "首发延时");
                director.playableGraph.Evaluate(0.04f);
                Assert.AreEqual(0.07d, director.time, 0.0001d);
                Assert.AreEqual(5, ActiveWarnings().Length);
                director.Pause();
                tick(0.25f);
                Assert.AreEqual(5, ActiveWarnings().Length, "暂停时不开始新的预警");
                director.Resume();
                tick(0.21f);
                Assert.AreEqual(6, ActiveWarnings().Length);
                director.Stop();
                tick(0.5f);
                Assert.AreEqual(6, ActiveWarnings().Length, "停止后取消尚未开始的预警");
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(clip.asset);
                Object.Destroy(track);
                Object.Destroy(timeline);
                Object.Destroy(data);
            }
        }

        [UnityTest]
        public IEnumerator TimelinePrecisionAndMovingOrigin()
        {
            yield return StartTileDuel();
            var root = new GameObject("Moving origin");
            var source = new GameObject("Emitter").transform;
            source.SetParent(root.transform, false);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            var data = ScriptableObject.CreateInstance<BulletPatternData>();
            data.layers.Add(new EmitLayer
            {
                layerType = EmitLayerType.WarningAttack, warningAnchor = WarningAnchor.Fixed,
                relativeToEmitter = true, areaDamage = 0, warningSeconds = 5f
            });
            data.waveCount = 2;
            data.fireRate = 2;
            var fast = Object.Instantiate(data);
            fast.fireRate = 10;
            var animation = new AnimationClip();
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.Manual;
            director.extrapolationMode = DirectorWrapMode.Loop;
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 2d;
            try
            {
#if UNITY_EDITOR
                UnityEditor.AnimationUtility.SetEditorCurve(animation,
                    UnityEditor.EditorCurveBinding.FloatCurve("Emitter", typeof(Transform), "m_LocalPosition.x"),
                    AnimationCurve.Linear(0f, 0f, 1f, 8f));
                var motion = timeline.CreateTrack<AnimationTrack>();
                motion.CreateClip(animation);
                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
#endif
                var track = timeline.CreateTrack<BulletPatternTrack>();
                var first = track.CreateClip<BulletPatternClip>();
                ((BulletPatternClip)first.asset).pattern = data;
                first.start = 0.25d;
                first.duration = 1d;
                var second = track.CreateClip<BulletPatternClip>();
                ((BulletPatternClip)second.asset).pattern = fast;
                second.start = 0.9d;
                second.duration = 0.5d;
                director.playableAsset = timeline;
                director.SetGenericBinding(track, source);
#if UNITY_EDITOR
                director.SetGenericBinding(motion, animator);
#endif
                director.Play();
                director.Evaluate();
#if !UNITY_EDITOR
                source.localPosition = Vector3.right * 8f;
#endif
                director.playableGraph.Evaluate(1f);
                float endX = source.position.x;
                var atOne = ActiveWarnings();
                director.playableGraph.Evaluate(0.01f);
                int after = ActiveWarnings().Length;
                director.Stop();
                timeline.fixedDuration = 0.1d;
                first.start = 0.05d;
                first.duration = 0.05d;
                data.waveCount = 1;
                director.time = 0d;
                director.Play();
                director.Evaluate();
                director.playableGraph.Evaluate(0.03f);
                director.playableGraph.Evaluate(0.19f);
                int crossed = ActiveWarnings().Length - after;
                Assert.AreEqual(4, atOne.Length);
                Assert.AreEqual(4, after, "落在小数边界上的一波不能在下一帧重复触发");
                Assert.AreEqual(2, crossed, "一次更新跨过两个循环时每轮都要触发");
                Assert.AreEqual(8f, endX, 0.01f);
                Assert.AreEqual(2f, atOne[0].State.X, 0.01f, "前一波在移动发射点的较早位置出现");
                Assert.AreEqual(6f, atOne[1].State.X, 0.01f);
                Assert.AreEqual(7.2f, atOne[2].State.X, 0.01f);
                Assert.AreEqual(8f, atOne[3].State.X, 0.01f);
            }
            finally
            {
                director.Stop();
                Object.Destroy(root);
                foreach (var track in timeline.GetOutputTracks())
                {
                    foreach (var clip in track.GetClips()) Object.Destroy(clip.asset);
                    Object.Destroy(track);
                }
                Object.Destroy(timeline);
                Object.Destroy(animation);
                Object.Destroy(data);
                Object.Destroy(fast);
            }
        }

        private IEnumerator RandomWarningsReachGuest(Room guest, BattleFrame frame)
        {
            var game = DreamDreamGame.Active;
            var bounds = ((BlackAndWhiteRuleHandler)game.Rules).WarningBounds;
            var template = Object.Instantiate(Resources.Load<BulletPatternData>("BulletPatterns/Moonfall"));
            try
            {
                var layer = template.layers[0];
                layer.warningAnchor = WarningAnchor.Random;
                layer.randomBounds = new Rect(100, 100, 12, 12);
                layer.useMapBounds = true;
                layer.warningCount = 3;
                layer.randomOffsetRadius = 1.5f;
                layer.areaDamage = 0;
                game.Patterns.Emit(template, Vector3.zero, Quaternion.identity, 0, 0);
                yield return Until(() =>
                {
                    frame.Decode(guest.SceneFrame, guest.Game);
                    return frame.Areas.Count(a => a.Radius == layer.areaRadius) == 3;
                }, "远端收到房主生成的三个随机预警", 3);
                var hosts = ActiveWarnings();
                foreach (var area in frame.Areas.Where(a => a.Radius == layer.areaRadius))
                {
                    Assert.AreEqual(hosts.Single(h => h.State.Id == area.Id).transform.position, new Vector3(area.X, area.Y, area.Z));
                    Assert.IsTrue(area.X >= bounds.xMin + area.Radius - 0.001f && area.X <= bounds.xMax - area.Radius + 0.001f);
                    Assert.IsTrue(area.Z >= bounds.yMin + area.Radius - 0.001f && area.Z <= bounds.yMax - area.Radius + 0.001f);
                    Assert.Greater(area.WarningEffect, 0);
                }
            }
            finally { Object.Destroy(template); }
        }
    }
}
