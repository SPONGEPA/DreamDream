using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DreamNet;
using NUnit.Framework;
using Script;
using Script.Charactor.Pattern;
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
        [Test]
        public void WarningRangeGeometryAndAnchors()
        {
            var data = ScriptableObject.CreateInstance<BulletPatternData>();
            var template = ScriptableObject.CreateInstance<WarningRangeTemplate>();
            try
            {
                var layer = new EmitLayer { layerType = EmitLayerType.WarningAttack, areaRadius = 1.4f };
                data.layers.Add(layer);
                var turn = Quaternion.Euler(0f, 90f, 0f);
                Assert.IsTrue(layer.ResolveRange(turn).SameDimensions(AreaRange.Circle(1.4f)));
                layer.rangeTemplate = template;
                layer.rangeFollowsEmitter = true;
                template.width = 2f;
                template.length = 6f;
                var rectangle = layer.ResolveRange(turn);
                Assert.AreEqual(90f, rectangle.Yaw, 0.001f);
                Assert.IsTrue(WarningGeometry.Contains(rectangle, 3f, 1f));
                Assert.IsFalse(WarningGeometry.Contains(rectangle, 0f, 1.01f));
                var sector = AreaRange.Sector(3f, 90f, 90f);
                Assert.IsTrue(WarningGeometry.Contains(sector, 0f, 0f));
                Assert.IsTrue(WarningGeometry.Contains(sector, 2f, -2f));
                Assert.IsFalse(WarningGeometry.Contains(sector, 1f, 1.1f));
                Assert.IsTrue(WarningGeometry.Contains(AreaRange.Sector(3f, 270f, 0f), 2f, -1f));
                Assert.IsFalse(WarningGeometry.Contains(AreaRange.Sector(3f, 270f, 0f), 0f, -1f));
                var ring = AreaRange.Ring(3f, 1.5f);
                Assert.IsFalse(WarningGeometry.Contains(ring, 0f, 0f));
                Assert.IsTrue(WarningGeometry.Contains(ring, 0f, 1.5f));
                Assert.IsTrue(WarningGeometry.Contains(ring, 3f, 0f));
                Assert.IsFalse(WarningGeometry.Contains(ring, 3.01f, 0f));
                var cross = AreaRange.Cross(2f, 6f, 45f);
                Assert.IsTrue(WarningGeometry.Contains(cross, 2f, 2f));
                Assert.IsFalse(WarningGeometry.Contains(cross, 0f, 2f));

                var areas = new List<PatternArea>();
                var shots = new List<BulletShot>();
                var field = new Rect(-12f, -6f, 24f, 16f);
                layer.warningAnchor = WarningAnchor.Random;
                layer.rangeYaw = -53f;
                layer.warningCount = 12;
                layer.randomOffsetRadius = 40f;
                layer.originOffset = new Vector3(2f, 0f, -3f);
                foreach (AreaShape shape in System.Enum.GetValues(typeof(AreaShape)))
                {
                    template.shape = shape;
                    areas.Clear();
                    data.GenerateWave(Vector3.zero, turn, 0, null, shots, areas, 41, field);
                    Assert.AreEqual(12, areas.Count);
                    Assert.IsEmpty(shots);
                    foreach (var area in areas)
                    {
                        Assert.AreEqual(shape, area.Range.Shape);
                        Assert.AreEqual(area.Range.Directional ? 37f : 0f, area.Range.Yaw, 0.001f);
                        WarningGeometry.DrawOutline(area.Range, 1f, (a, b) =>
                        {
                            Assert.That(area.Center.x + a.x, Is.InRange(field.xMin - 0.0001f, field.xMax + 0.0001f));
                            Assert.That(area.Center.z + a.y, Is.InRange(field.yMin - 0.0001f, field.yMax + 0.0001f));
                        });
                    }
                }
                template.shape = AreaShape.Sector;
                template.angle = 90f;
                template.radius = 4f;
                layer.rangeYaw = 0f;
                layer.warningCount = 1;
                layer.useMapBounds = false;
                layer.randomBounds = new Rect(5f, -1f, 2f, 2f);
                areas.Clear();
                data.GenerateWave(Vector3.zero, turn, 0, null, shots, areas, 42, field);
                Assert.Less((areas.Single().Center - new Vector3(4f, 0f, 0f)).sqrMagnitude, 0.00001f,
                    "比场地大的扇形按覆盖区域居中，不按扇形顶点居中");
                layer.rangeTemplate = null;
                Assert.AreEqual(1.4f, layer.ResolveRange(turn).Radius);

                var frame = new BattleFrame { Map = Arena.Tiles };
                foreach (var invalid in new[]
                {
                    AreaRange.Rectangle(0f, 4f, 0f), AreaRange.Sector(2f, 361f, 0f), AreaRange.Sector(2f, 90f, float.NaN),
                    AreaRange.Cross(5f, 2f, 0f), AreaRange.Ring(2f, 2f), AreaRange.Circle(float.PositiveInfinity)
                })
                {
                    frame.Areas.Clear();
                    frame.Areas.Add(new BattleFrame.Area { Id = 1, Range = invalid, Duration = 1f });
                    Assert.Throws<System.IO.InvalidDataException>(() => frame.Encode());
                }
            }
            finally
            {
                Object.Destroy(data);
                Object.Destroy(template);
            }
        }

        [UnityTest]
        public IEnumerator WarningRangeDamageAndViews()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var actors = game.GetCharacters();
            var tick = BattleClock(game.Patterns);
            var data = Object.Instantiate(Resources.Load<BulletPatternData>("BulletPatterns/Moonfall"));
            var template = ScriptableObject.CreateInstance<WarningRangeTemplate>();
            var layer = data.layers[0];
            layer.warningAnchor = WarningAnchor.Fixed;
            layer.fixedPosition = Vector3.zero;
            layer.warningSeconds = 0.5f;
            layer.areaDamage = 5;
            template.width = 2f;
            template.length = 6f;
            template.radius = 3f;
            template.innerRadius = 1.5f;
            template.angle = 90f;
            PatternAreaView pooled = null;
            Mesh[] original = null;
            void Move(int index, Vector2 xz)
            {
                var actor = actors[index];
                var point = new Vector3(xz.x, actor.transform.position.y, xz.y);
                actor.transform.position = point;
                actor.GetComponent<Rigidbody>().position = point;
            }
            void CheckArea(AreaShape shape, float yaw, Vector2 inside, Vector2 outside)
            {
                template.shape = shape;
                layer.rangeTemplate = shape == AreaShape.Circle ? null : template;
                layer.rangeYaw = yaw;
                Move(0, outside);
                Move(1, inside);
                int hp0 = actors[0].GetHP(), hp1 = actors[1].GetHP();
                game.Patterns.Emit(data, Vector3.zero, Quaternion.identity, 0, 0);
                var shown = ActiveWarnings().Single();
                Assert.AreEqual(shape, shown.State.Range.Shape);
                Assert.IsTrue(shown.warning.activeSelf && !shown.impact.activeSelf);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, yaw, 0f), shown.transform.rotation), 0.01f);
                var filters = new[] { shown.warning.transform.Find("Boundary").GetComponent<MeshFilter>(),
                    shown.progress.GetComponent<MeshFilter>(), shown.impact.GetComponent<MeshFilter>() };
                var meshes = filters.Select(f => f.sharedMesh).ToArray();
                if (pooled == null) { pooled = shown; original = meshes; }
                Assert.AreSame(pooled, shown, "复用同一预警实例");
                for (int i = 0; i < meshes.Length; i++)
                {
                    Assert.AreEqual(shape == AreaShape.Circle, meshes[i] == original[i]);
                    Assert.AreEqual(i == 1 ? 3 : 4, meshes[i].subMeshCount);
                }
                template.shape = AreaShape.Circle;
                layer.rangeYaw = 0f;
                tick(0.25f);
                Assert.AreEqual(shape, shown.State.Range.Shape);
                Assert.AreEqual(hp0, actors[0].GetHP());
                Assert.AreEqual(hp1, actors[1].GetHP());
                CollectionAssert.AreEqual(meshes, filters.Select(f => f.sharedMesh).ToArray());
                if (shape == AreaShape.Ring)
                    foreach (var v in meshes[1].vertices)
                        Assert.GreaterOrEqual(new Vector2(v.x, v.z).magnitude * shown.progress.localScale.x, template.innerRadius - 0.001f);
                Move(0, inside);
                Move(1, outside);
                tick(0.251f);
                Assert.IsTrue(shown.impact.activeSelf && !shown.warning.activeSelf);
                Assert.AreEqual(hp0 - 5, actors[0].GetHP(), shape + " 生效时进入范围");
                Assert.AreEqual(hp1, actors[1].GetHP(), shape + " 生效前走到安全区");
                tick(0.26f);
                Assert.IsEmpty(ActiveWarnings());
            }
            try
            {
                CheckArea(AreaShape.Circle, 0f, Vector2.zero, new Vector2(2f, 0f));
                CheckArea(AreaShape.Rectangle, 90f, new Vector2(2.95f, 0.95f), new Vector2(0f, 1.2f));
                CheckArea(AreaShape.Ring, 0f, new Vector2(2f, 0f), Vector2.zero);
                CheckArea(AreaShape.Sector, 90f, new Vector2(2f, 0f), new Vector2(-1f, 0f));
                CheckArea(AreaShape.Cross, 0f, new Vector2(0f, 2.9f), new Vector2(1.4f, 1.4f));
                CheckArea(AreaShape.Circle, 0f, Vector2.zero, new Vector2(2f, 0f));

                layer.warningAnchor = WarningAnchor.LockPlayer;
                layer.warningCount = 2;
                layer.warningInterval = 0.1f;
                layer.rangeTemplate = template;
                template.shape = AreaShape.Cross;
                Move(0, Vector2.zero);
                Move(1, new Vector2(0.5f, 0f));
                int hp = actors[0].GetHP();
                game.Patterns.Emit(data, Vector3.zero, Quaternion.identity, 0, 0);
                Assert.AreEqual(2, ActiveWarnings().Length);
                tick(0.101f);
                Assert.AreEqual(4, ActiveWarnings().Length);
                tick(0.41f);
                Assert.AreEqual(hp - 5, actors[0].GetHP(), "同次重叠不重复扣血");
                tick(0.1f);
                Assert.AreEqual(hp - 10, actors[0].GetHP(), "不同次预警分别生效");
            }
            finally
            {
                Object.Destroy(data);
                Object.Destroy(template);
            }
        }

        [UnityTest]
        public IEnumerator WarningRangeTimelineAndNetwork()
        {
            yield return OpenMenu();
            var host = view.Room;
            Assert.IsTrue(host.Host("房主", 0, true));
            host.Choose(Side.Demon);
            var guest = Peer();
            Assert.IsTrue(guest.Join("远端", "127.0.0.1", host.Port));
            yield return StartHostRound(guest, Arena.Tiles);
            var frame = new BattleFrame();
            var go = new GameObject("Rotated warning origin");
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            var track = timeline.CreateTrack<BulletPatternTrack>();
            var clip = track.CreateClip<BulletPatternClip>();
            var director = go.AddComponent<PlayableDirector>();
            try
            {
                var example = Resources.Load<BulletPatternData>("BulletPatterns/RangeShowcase");
                ((BulletPatternClip)clip.asset).pattern = example;
                clip.duration = 2d;
                clip.start = 0d;
                go.transform.SetPositionAndRotation(Vector3.forward, Quaternion.Euler(0f, 17f, 0f));
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                director.playableAsset = timeline;
                director.SetGenericBinding(track, go.transform);
                director.Play();
                director.Evaluate();
                director.playableGraph.Evaluate(0.05f);
                var first = ActiveWarnings().Select(v => v.State).ToArray();
                Assert.AreEqual(5, first.Length);
                Assert.AreEqual(5, first.Select(a => a.Range.Shape).Distinct().Count());
                for (int i = 0; i < first.Length; i++)
                {
                    var layer = example.layers[i];
                    var pose = go.transform.TransformPoint(layer.fixedPosition);
                    Assert.Less((pose - new Vector3(first[i].X, first[i].Y, first[i].Z)).sqrMagnitude, 0.0001f);
                    Assert.AreEqual(first[i].Range.Directional ? layer.rangeYaw + 17f : 0f, first[i].Range.Yaw, 0.001f);
                }
                go.transform.rotation = Quaternion.identity;
                yield return Until(() =>
                {
                    frame.Decode(guest.SceneFrame, guest.Game);
                    return first.All(expected => frame.Areas.Any(a => a.Id == expected.Id && !a.Impact));
                }, "客机收到五种预警");
                foreach (var expected in first)
                {
                    var actual = frame.Areas.Single(a => a.Id == expected.Id);
                    Assert.AreEqual(expected.X, actual.X);
                    Assert.AreEqual(expected.Z, actual.Z);
                    Assert.IsTrue(expected.Range.SameDimensions(actual.Range));
                    Assert.AreEqual(expected.Range.Yaw, actual.Range.Yaw);
                }
                yield return Until(() =>
                {
                    frame.Decode(guest.SceneFrame, guest.Game);
                    return first.All(expected => frame.Areas.Any(a => a.Id == expected.Id && a.Impact && a.Range.SameDimensions(expected.Range)));
                }, "客机收到原形状的生效状态", 6f);
            }
            finally
            {
                director.Stop();
                Object.Destroy(clip.asset);
                Object.Destroy(track);
                Object.Destroy(timeline);
                Object.Destroy(go);
            }
        }
    }
}
