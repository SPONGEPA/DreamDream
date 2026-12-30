using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DreamNet;
using NUnit.Framework;
using Script;
using Script.Charactor;
using Script.Charactor.Bullet;
using Script.Charactor.Pattern;
using Script.Dreamer;
using Script.Map.BlackAndWhite;
using Script.PageState;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        private IEnumerator StartTileDuel()
        {
            var info = new Dictionary<string, string>
            {
                { "mapname", "BlackAndWhite" }, { "charactername", "Light" }, { "soloRace", "1" },
                { "weaponname", "ShotGun3" }, { "bulletname", "NormalBullet" }
            };
            controller.SetState(new BattleState(controller, info), "BattleState");
            yield return Until(() => InBattle, "黑白块单人对战");
        }

        [UnityTest]
        public IEnumerator DreamToyCombatVisualsFollowTeamAndHealth()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var actor = game.LocalCharacter;
            foreach (var model in new[] { "FireBall", "DreamStar" })
            {
                var view = Object.Instantiate(Resources.Load<BulletGameObject>("Prefab/Bullet/" + model));
                try
                {
                    Assert.IsTrue(view.keepModelScale);
                    Assert.IsEmpty(view.GetComponentsInChildren<Collider>(true));
                    Assert.IsEmpty(view.GetComponentsInChildren<TrailRenderer>(true));
                    var core = view.GetComponentsInChildren<MeshRenderer>().Single();
                    Assert.AreEqual(0.10f, core.transform.lossyScale.x * 0.5f, 0.0001f);
                    var danger = core.sharedMaterial;
                    Assert.AreEqual("MyShader/DreamToyCombat", danger.shader.name);
                    Assert.AreEqual(model == "FireBall" ? "DangerPearl" : "DangerStar", danger.name);
                    view.SetBelong(actor.GetBelong());
                    view.DistinguishBulletGameObject();
                    Assert.AreEqual("FriendlyPearl", core.sharedMaterial.name);
                    view.gameObject.SetActive(false);
                    view.SetBelong(3 - actor.GetBelong());
                    view.gameObject.SetActive(true);
                    view.DistinguishBulletGameObject();
                    Assert.AreSame(danger, core.sharedMaterial);
                    view.SetBelong(0);
                    view.DistinguishBulletGameObject();
                    Assert.AreSame(danger, core.sharedMaterial);
                }
                finally
                {
                    Object.Destroy(view.gameObject);
                }
            }

            var feedback = actor.GetComponent<DreamToyFeedback>();
            Assert.IsNotNull(feedback);
            var duration = typeof(DreamToyFeedback).GetField("_duration", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.AreEqual(0f, duration.GetValue(feedback));
            actor.SetHP(-1);
            Assert.AreEqual(0.14f, duration.GetValue(feedback));
            actor.SetHP(-actor.GetHP());
            Assert.IsTrue(actor.IsDead);
            Assert.AreEqual(0.38f, duration.GetValue(feedback));
            actor.SetHP(-1);
            Assert.AreEqual(0.38f, duration.GetValue(feedback));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0f, duration.GetValue(feedback));
            yield return Until(() => !actor.IsDead, "软胶特效结束后正常复活", 4f);
            Assert.AreEqual(0f, duration.GetValue(feedback));
            game.GameOver(-1);
        }

        [UnityTest]
        public IEnumerator PlayerAssemblyAndDreamerPatterns()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var boss = Object.FindObjectsOfType<PatternDreamer>().Single();
            Assert.AreEqual("dreamerposition", boss.transform.parent.name);
            Assert.AreEqual(Vector3.zero, boss.transform.localPosition);
            Assert.IsEmpty(boss.GetComponentsInChildren<HPElement>(true));
            Assert.IsEmpty(boss.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(boss.GetComponentsInChildren<Rigidbody>(true));
            Assert.AreEqual(2, game.GetCharacters().Count);
            Assert.AreEqual(96, GameObject.Find("lattices").transform.childCount);
            Assert.IsEmpty(Object.FindObjectsOfType<PatternAreaView>());
            var original = (DataWeapon)game.LocalCharacter.GetWeapon();
            var other = (DataWeapon)game.GetCharacters().Single(c => !c.IsLocalPlayer).GetWeapon();
            var first = original.RuntimePattern;
            var second = other.RuntimePattern;
            Assert.AreNotSame(first, second);
            Assert.AreNotSame(first.layers.Single(), second.layers.Single());
            var selected = original.GetConfig();
            var table = WeaponConfigDatabase.Get(selected.id);
            int saved = table.bulletId, otherId = second.layers[0].bulletId;
            Assert.AreEqual(BulletConfigDatabase.Get("NormalBullet").id, first.layers[0].bulletId);
            Assert.AreEqual(HideFlags.HideAndDontSave, first.hideFlags);
            Assert.AreEqual(1f / selected.fireRate, first.fireRate, 0.0001f);
            Assert.AreEqual(1, first.waveCount);
            Assert.IsFalse(first.loop);
            var single = WeaponConfigDatabase.AllOrdered.First(c => c.fireMode == WeaponFireMode.Single);
            original.SetConfigById(single.id);
            Assert.AreEqual(EmitShape.Single, first.layers.Single().shape);
            Assert.AreEqual(single.bulletId, first.layers[0].bulletId);
            Assert.AreEqual(1, first.GetShotCountPerWave());
            original.SetConfig(selected);
            Assert.AreSame(first, original.RuntimePattern);
            Assert.AreEqual(EmitShape.Fan, first.layers.Single().shape);
            Assert.AreEqual(selected.bulletNum, first.GetShotCountPerWave());
            Assert.AreEqual(selected.fireAngle, first.layers[0].angleRange);
            Assert.AreEqual(otherId, second.layers[0].bulletId);
            Assert.AreEqual(saved, table.bulletId);

            var shots = new List<BulletShot>();
            first.GenerateWave(Vector3.zero, Quaternion.identity, 0, shots);
            Assert.AreEqual(-selected.fireAngle * 0.5f, Vector3.SignedAngle(Vector3.forward, shots.First().direction, Vector3.up), 0.01f);
            Assert.AreEqual(selected.fireAngle * 0.5f, Vector3.SignedAngle(Vector3.forward, shots.Last().direction, Vector3.up), 0.01f);
            yield return Until(() =>
            {
                int before = game.ActiveBullets.Count;
                original.Fire();
                if (before == game.ActiveBullets.Count) return false;
                Assert.AreEqual(before + shots.Count, game.ActiveBullets.Count);
                original.Fire();
                Assert.AreEqual(before + shots.Count, game.ActiveBullets.Count, "一次输入不能绕过原冷却");
                return true;
            }, "玩家按临时模板发射");
            Assert.AreSame(first, original.RuntimePattern);

            var ring = boss.patterns[1];
            shots.Clear();
            ring.GenerateWave(Vector3.zero, Quaternion.identity, 0, shots);
            Assert.AreEqual(16, shots.Count);
            for (int i = 0; i < shots.Count; i++)
                Assert.AreEqual(22.5f, Vector3.Angle(shots[i].direction, shots[(i + 1) % shots.Count].direction), 0.01f);
            Assert.IsTrue(shots.All(s => s.layer == ring.layers[0]));
            var tiles = (BlackAndWhiteRuleHandler)game.Rules;
            yield return Until(() => Object.FindObjectsOfType<PatternAreaView>().Length > 0, "首轮预警", 10);
            Assert.LessOrEqual(tiles.Remaining, 86.01f);
            yield return Until(() => game.ActiveBullets.Keys.Count(b => b.GetBelong() == 0) == 16, "五波预警后的环形扩散", 12);
            var ringIds = game.ActiveBullets.Where(p => p.Key.GetBelong() == 0).Select(p => p.Value).ToArray();
            foreach (var bullet in game.ActiveBullets.Keys.Where(b => b.GetBelong() == 0))
            {
                var config = ((DataBullet)bullet).GetConfig();
                Assert.AreEqual("DreamStar", config.bulletName);
                Assert.IsTrue(config.patternOnly);
                var visual = bullet.GetComponentInChildren<BulletGameObject>();
                Assert.IsNotNull(visual.GetComponentInChildren<MeshRenderer>());
                Assert.IsTrue(visual.keepModelScale);
                Assert.Less((visual.transform.lossyScale - Vector3.one).sqrMagnitude, 0.0001f);
                Assert.AreEqual(ring.layers[0].speedOverride, bullet.GetComponent<Rigidbody>().velocity.magnitude, 0.001f);
            }
            var spiralIds = new HashSet<int>();
            yield return Until(() =>
            {
                foreach (var pair in game.ActiveBullets)
                    if (pair.Key.GetBelong() == 0 && !ringIds.Contains(pair.Value)) spiralIds.Add(pair.Value);
                return spiralIds.Count >= 30;
            }, "双层旋转模板三波", 11);
            Assert.AreEqual(30, spiralIds.Count);
            Assert.IsFalse(game.ActiveBullets.Values.Any(ringIds.Contains));
            yield return Until(() => Object.FindObjectsOfType<PatternAreaView>().Length > 0, "轮播回到预警圈", 9);
            game.GameOver(-1);
            yield return WaitForPage("GameOverState", "ReplayBtn");
            Assert.IsNull(DreamDreamGame.Active);
            Assert.IsTrue(first == null && second == null, "换场后释放角色临时模板");
            Assert.IsTrue(ring != null, "不释放正式模板");
            Assert.IsEmpty(Object.FindObjectsOfType<PatternAreaView>());
            Assert.IsEmpty(Object.FindObjectsOfType<PatternDreamer>());
        }

        [UnityTest]
        public IEnumerator DreamerTelegraphsReachGuests()
        {
            yield return OpenMenu();
            var host = view.Room;
            Assert.IsTrue(host.Host("房主", 0, true));
            host.Choose(Side.Demon);
            var guest = Peer();
            Assert.IsTrue(guest.Join("远端", "127.0.0.1", host.Port));
            yield return StartHostRound(guest, Arena.Tiles);
            var game = DreamDreamGame.Active;
            var frame = new BattleFrame();
            frame.Decode(guest.SceneFrame, guest.Game);
            Assert.IsEmpty(frame.Areas);
            var angel = game.Player(2);
            var demon = game.Player(1);
            int hp1 = demon.GetHP(), hp2 = angel.GetHP();
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                return frame.Areas.Count == 2 && frame.Areas.All(a => !a.Impact);
            }, "客机收到两名玩家的预警圈", 10);
            Assert.AreEqual(hp1, demon.GetHP());
            Assert.AreEqual(hp2, angel.GetHP());
            var circles = Object.FindObjectsOfType<PatternAreaView>();
            foreach (var actor in game.GetCharacters())
            {
                var p = actor.transform.position;
                Assert.IsTrue(frame.Areas.Any(a => Mathf.Abs(p.x - a.X) < 0.05f && Mathf.Abs(p.z - a.Z) < 0.05f));
            }
            foreach (var a in frame.Areas)
            {
                var circle = circles.Single(v => v.State.Id == a.Id);
                Assert.AreEqual(circle.transform.position, new Vector3(a.X, a.Y, a.Z));
                Assert.AreEqual(1.8f, a.Radius);
                Assert.AreEqual(1.6f, a.Duration);
                Assert.Greater(a.WarningEffect, 0);
                Assert.Greater(a.ImpactEffect, 0);
                Assert.AreEqual(a.WarningEffect, circle.State.WarningEffect);
                Assert.AreEqual(a.ImpactEffect, circle.State.ImpactEffect);
                Assert.AreEqual(Object.FindObjectOfType<PatternDreamer>().director.time, frame.PatternTime, 0.25d);
                Assert.IsTrue(circle.warning.activeSelf && !circle.impact.activeSelf);
            }
            var fixedCenters = frame.Areas.Select(a => new Vector3(a.X, a.Y, a.Z)).ToArray();
            var safe = new[] { new Vector3(-7, 0, 5), new Vector3(7, 0, 5), new Vector3(0, 0, -3) }
                .First(p => fixedCenters.All(q => Vector3.Distance(p, q) > 3f));
            safe.y = angel.transform.position.y;
            angel.transform.position = safe;
            angel.GetComponent<Rigidbody>().position = safe;
            var firstIds = new HashSet<int>(frame.Areas.Select(a => a.Id));
            var seen = new HashSet<int>(firstIds);
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                foreach (var area in frame.Areas) seen.Add(area.Id);
                return frame.Areas.Count(a => firstIds.Contains(a.Id) && a.Impact) == firstIds.Count;
            }, "首波结算，同时保留下一波预警", 5);
            CollectionAssert.AreEqual(fixedCenters, frame.Areas.Where(a => firstIds.Contains(a.Id)).Select(a => new Vector3(a.X, a.Y, a.Z)).ToArray());
            Assert.IsTrue(frame.Areas.Any(a => !a.Impact && !firstIds.Contains(a.Id) && Mathf.Abs(a.X - safe.x) < 0.1f && Mathf.Abs(a.Z - safe.z) < 0.1f));
            Assert.AreEqual(hp1 - 12, demon.GetHP());
            Assert.AreEqual(hp2, angel.GetHP(), "走出原圈后不结算");
            Assert.AreEqual(demon.GetHP(), frame.Actors.Single(a => a.Id == 1).Hp);
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                foreach (var area in frame.Areas) seen.Add(area.Id);
                return !frame.Areas.Any(a => firstIds.Contains(a.Id));
            }, "第一波回收，第二波继续预警", 3);
            Assert.AreEqual(hp1 - 12, demon.GetHP(), "同一次预警只结算一次");
            yield return Until(() => angel.GetHP() < hp2, "第二波自然重新锁定天使", 4);
            Assert.AreEqual(hp2 - 12, angel.GetHP());
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                foreach (var area in frame.Areas) seen.Add(area.Id);
                return frame.Areas.Count == 0;
            }, "五波预警全部回收", 8);
            Assert.AreEqual(10, seen.Count, "每位玩家每波一个预警，不叠加旧轮播");
            Assert.IsEmpty(Object.FindObjectsOfType<PatternAreaView>());
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                return frame.Bullets.Any(b => b.Team == 0 && b.Model == 20);
            }, "客机收到中立星环", 8);
            yield return RandomWarningsReachGuest(guest, frame);
            Assert.AreEqual(2, frame.Actors.Count);
            var rule = (BlackAndWhiteRuleHandler)game.Rules;
            typeof(BlackAndWhiteRuleHandler).GetProperty(nameof(rule.Remaining)).SetValue(rule, 0.001f);
            yield return Until(() => guest.Game.State == Phase.Result && DreamDreamGame.Active == null, "正常结算");
        }
    }
}
