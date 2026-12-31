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
            foreach (var (model, diameter, finish, material) in new[]
            {
                ("FireBall", .25f, 0, "Pearl"), ("JellyLarge", .16f, 0, "Pearl"),
                ("HardCandy", .15f, 1, "Candy"), ("HardCandyLarge", .16f, 1, "Candy"),
                ("DreamStar", .30f, 2, "Star")
            })
            {
                var view = Object.Instantiate(Resources.Load<BulletGameObject>("Prefab/Bullet/" + model));
                try
                {
                    Assert.IsTrue(view.keepModelScale);
                    Assert.IsEmpty(view.GetComponentsInChildren<Collider>(true));
                    Assert.IsEmpty(view.GetComponentsInChildren<TrailRenderer>(true));
                    var core = view.GetComponentsInChildren<MeshRenderer>().Single();
                    var danger = core.sharedMaterial;
                    Assert.AreEqual("MyShader/DreamToyCombat", danger.shader.name);
                    Assert.AreEqual("Danger" + material, danger.name);
                    Assert.AreEqual((float)finish, danger.GetFloat("_Finish"));
                    Assert.AreEqual(finish == 2 ? 2f : 0f, danger.GetFloat("_Symbol"));
                    Assert.IsEmpty(view.GetComponentsInChildren<Rigidbody>(true));
                    var mesh = core.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsNotNull(mesh);
                    Assert.Greater(mesh.vertexCount, 4);
                    var size = Vector3.Scale(mesh.bounds.size, core.transform.lossyScale) * danger.GetFloat("_BulletSize");
                    Assert.AreEqual(diameter, size.x, .001f);
                    Assert.AreEqual(diameter, size.y, .001f);
                    Assert.AreEqual(diameter, size.z, .001f);
                    Assert.IsFalse(danger.IsKeywordEnabled("_TOY_BURST"));
                    view.SetBelong(actor.GetBelong());
                    view.DistinguishBulletGameObject();
                    var friendly = core.sharedMaterial;
                    Assert.AreEqual("Friendly" + material, friendly.name);
                    Assert.AreEqual((float)finish, friendly.GetFloat("_Finish"));
                    Assert.AreEqual(1f, friendly.GetFloat("_Symbol"));
                    Assert.AreEqual(danger.GetFloat("_BulletSize"), friendly.GetFloat("_BulletSize"));
                    Assert.Less(friendly.renderQueue, danger.renderQueue);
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
        public IEnumerator MoonKeeperChoosesAndTelegraphsBeforeFiring()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var boss = Object.FindObjectOfType<PatternDreamer>();
            Assert.AreEqual(5, boss.skillSet.skills.Length);
            var original = boss.director.playableAsset;
            var scale = boss.sleeper.localScale;
            var ring = boss.orbit.localScale;
            yield return Until(() => boss.Stage == CastStage.Windup, "动态首招前摇", 4);
            var first = boss.SkillId;
            Assert.That(first, Is.InRange((byte)1, (byte)3));
            Assert.AreSame(boss.skillSet.skills.Single(s => (byte)s.motion == first).timeline, boss.director.playableAsset);
            Assert.IsEmpty(ActiveWarnings());
            Assert.IsFalse(game.ActiveBullets.Keys.Any(b => b.GetBelong() == 0));
            yield return Until(() => boss.SkillTime > .2f, "蓄力形变", 2);
            Assert.AreNotEqual(ring, boss.orbit.localScale);
            if (first == 1) Assert.IsTrue(boss.sleeper.Find("Plaster windup").gameObject.activeSelf);
            float time = boss.SkillTime;
            float speed = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                Assert.AreEqual(time, boss.SkillTime);
            }
            finally { Time.timeScale = speed; }
            yield return Until(() => boss.Stage == CastStage.Release, "原模板首波", 3);
            if (first == 3) Assert.AreEqual(16, game.ActiveBullets.Keys.Count(b => b.GetBulletName() == "DreamStar"));
            else Assert.AreEqual(2, ActiveWarnings().Length);
            if (first == 1) Assert.AreEqual(2, game.ActiveBullets.Keys.Count(b => b.GetBulletName() == "PlasterRoll"));
            yield return Until(() => boss.Stage == CastStage.Recovery, "完整释放后收势", 7);
            yield return Until(() => boss.Stage == CastStage.Rest, "收势后恢复待机", 3);
            Assert.AreEqual(scale, boss.sleeper.localScale);
            Assert.AreEqual(ring, boss.orbit.localScale);
            Assert.AreEqual(0, boss.SkillId);
            yield return Until(() => boss.Stage == CastStage.Windup, "第二招", 6);
            Assert.AreNotEqual(first, boss.SkillId);
            game.GameOver(-1);
            if (boss != null) Assert.AreSame(original, boss.director.playableAsset);
        }

        [UnityTest]
        public IEnumerator MoonKeeperSkillTracksPreserveAllWaves()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var boss = Object.FindObjectOfType<PatternDreamer>();
            var original = boss.skillSet;
            var single = Object.Instantiate(original);
            var actors = game.GetCharacters();
            try
            {
                single.openingWait = 0f;
                var step = BattleClock(game.Patterns);
                var tick = typeof(PatternDreamer).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                foreach (var skill in original.skills)
                {
                    single.skills = new[] { skill };
                    UseSkillSet(single);
                    void Advance(float seconds) => tick.Invoke(boss, new object[] { game, seconds, 15f });
                    Advance(.01f);
                    Assert.AreEqual((byte)skill.motion, boss.SkillId);
                    Assert.AreEqual(CastStage.Windup, boss.Stage);
                    for (int i = 0; i < 110 && boss.Stage != CastStage.Recovery; i++) Advance(.05f);
                    Assert.AreEqual(CastStage.Recovery, boss.Stage, skill.motion.ToString());
                    var stars = game.ActiveBullets.Keys.Count(b => b.GetBulletName() == "DreamStar");
                    var stones = game.ActiveBullets.Keys.Count(b => b.GetBulletName() == "PlasterRoll");
                    Assert.AreEqual(skill.motion == BossMotion.StarRing ? 16 : skill.motion == BossMotion.TwinOrbit ? 30 : 0, stars);
                    Assert.AreEqual(skill.motion == BossMotion.PlasterRoll ? 2 : 0, stones);
                    step(.21f);
                    int warnings = skill.motion == BossMotion.MultiMoonfall ? 12 : skill.motion == BossMotion.Moonfall ? 10 : stones;
                    Assert.AreEqual(warnings, ActiveWarnings().Length, skill.motion.ToString());
                    var positions = actors.Select(actor => actor.transform.position).ToArray();
                    for (int i = 0; i < actors.Count; i++) actors[i].transform.position = positions[i] + Vector3.right * 50f;
                    step(7f);
                    step(.3f);
                    for (int i = 0; i < actors.Count; i++) actors[i].transform.position = positions[i];
                    Assert.IsEmpty(ActiveWarnings());
                }
            }
            finally
            {
                boss.skillSet = original;
                Object.Destroy(single);
                game.GameOver(-1);
            }
        }

        private static void UseFixedTimeline() => UseSkillSet(null);

        private static void UseSkillSet(BossSkillSet skills)
        {
            var boss = Object.FindObjectOfType<PatternDreamer>();
            boss.skillSet = skills;
            typeof(PatternDreamer).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(boss, new object[] { DreamDreamGame.Active });
        }

        [UnityTest]
        public IEnumerator PlayerAssemblyAndDreamerPatterns()
        {
            yield return StartTileDuel();
            UseFixedTimeline();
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
            yield return Until(() => tiles.Remaining <= 86.01f && Object.FindObjectsOfType<PatternAreaView>().Length > 0, "首轮落月预警", 10);
            bool Star(Script.Charactor.IBullet b) => b.GetBelong() == 0 && b.GetBulletName() == "DreamStar";
            yield return Until(() => game.ActiveBullets.Keys.Count(Star) == 16, "五波预警后的环形扩散", 12);
            var ringIds = game.ActiveBullets.Where(p => Star(p.Key)).Select(p => p.Value).ToArray();
            foreach (var bullet in game.ActiveBullets.Keys.Where(Star))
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
                    if (Star(pair.Key) && !ringIds.Contains(pair.Value)) spiralIds.Add(pair.Value);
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
        public IEnumerator PatternGroundContactRequiresPhysicalAndLayerFlags()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var tiles = (BlackAndWhiteRuleHandler)game.Rules;
            var boss = Object.FindObjectOfType<PatternDreamer>();
            bool directorEnabled = boss.director.enabled;
            var pattern = Object.Instantiate(Resources.Load<BulletPatternData>("BulletPatterns/PlasterRoll"));
            var layer = pattern.layers[0];
            var config = BulletConfigDatabase.Get(layer.bulletId);
            bool original = config.isPhysical;
            var step = BattleClock(game.Patterns);
            var actor = game.LocalCharacter;
            var other = game.GetCharacters().Single(a => a != actor);
            var point = new Vector3(-3f, other.transform.position.y, 3f);
            int cell = tiles.CellAt(point);
            try
            {
                boss.director.enabled = false;
                foreach (var flags in new[] { (false, true), (true, false), (true, true), (true, true) })
                {
                    config.isPhysical = flags.Item1;
                    layer.interactWithGround = flags.Item2;
                    actor.transform.position = new Vector3(3f, actor.transform.position.y, 3f);
                    other.transform.position = point;
                    int before = tiles.OwnerAt(cell);
                    game.Patterns.Emit(pattern, boss.transform.position, Quaternion.identity, 0, 0);
                    other.transform.position = new Vector3(-7f, point.y, -3f);
                    actor.transform.position = new Vector3(7f, actor.transform.position.y, -3f);
                    step(layer.flightTime);
                    tiles.OnMapUpdate();
                    Assert.AreEqual(flags.Item1 && flags.Item2 ? 3 - before : before, tiles.OwnerAt(cell));
                    step(10f);
                    Assert.IsEmpty(ActiveWarnings());
                }
                layer.lifetime = layer.flightTime * .5f;
                game.Patterns.Emit(pattern, boss.transform.position, Quaternion.identity, 0, 0);
                Assert.IsEmpty(ActiveWarnings());
                step(layer.lifetime);
                Assert.IsFalse(game.ActiveBullets.Keys.OfType<DataBullet>().Any(b => b.GetConfig().id == config.id));
            }
            finally
            {
                config.isPhysical = original;
                if (boss != null) boss.director.enabled = directorEnabled;
                Object.Destroy(pattern);
            }
        }

        [UnityTest]
        public IEnumerator PlasterRollLocksTargetsPushesAndRecycles()
        {
            yield return StartTileDuel();
            var game = DreamDreamGame.Active;
            var tiles = (BlackAndWhiteRuleHandler)game.Rules;
            var boss = Object.FindObjectOfType<PatternDreamer>();
            var pattern = Resources.Load<BulletPatternData>("BulletPatterns/PlasterRoll");
            var layer = pattern.layers.Single();
            var config = BulletConfigDatabase.Get(layer.bulletId);
            Assert.AreEqual(21, config.id);
            Assert.IsTrue(config.patternOnly && layer.UsesPlayers && !layer.IsWarning);
            Assert.AreEqual(BulletMoveType.ParabolicRoll, config.moveType);
            Assert.IsTrue(config.isPhysical && layer.interactWithGround);
            Assert.IsFalse(BulletConfigDatabase.Get(1).isPhysical);
            Assert.IsFalse(BulletConfigDatabase.Get(20).isPhysical);
            Assert.IsInstanceOf<IPatternShotStrategy>(BulletMoveStrategyFactory.Get(config.moveType));
            var start = tiles.VisualOrigin(boss.transform.position);
            var alternate = boss.transform.position + Vector3.right;
            Assert.AreEqual(alternate, tiles.VisualOrigin(alternate));
            Assert.AreEqual(boss.sleeper.position, start);
            Assert.AreEqual(4.5f, start.y, .4f);
            var actor = game.LocalCharacter;
            var other = game.GetCharacters().Single(a => a != actor);
            var target = new Vector3(3, actor.transform.position.y, 3);
            var missed = new Vector3(-3, other.transform.position.y, 3);
            actor.transform.position = target;
            other.transform.position = missed;
            int hp = actor.GetHP(), otherHp = other.GetHP();
            int cell = tiles.CellAt(missed), before = tiles.OwnerAt(cell);
            var step = BattleClock(game.Patterns);
            DataBullet[] Stones() => game.ActiveBullets.Keys.OfType<DataBullet>().Where(b => b.GetConfig().id == 21).ToArray();
            void Fire() => game.Patterns.Emit(pattern, boss.transform.position, Quaternion.identity, 0, 0);
            Fire();
            var pair = Stones();
            Assert.AreEqual(2, pair.Length);
            Assert.AreEqual(2, ActiveWarnings().Length);
            foreach (var stone in pair)
            {
                Assert.AreEqual(start, stone.transform.position);
                Assert.IsFalse(stone.GetComponent<Collider>().enabled);
                Assert.IsTrue(stone.GetComponent<Rigidbody>().isKinematic);
                var shell = stone.GetComponentInChildren<PlasterRollView>();
                Assert.AreEqual(1.6f, shell.transform.lossyScale.x, .001f);
                Assert.AreEqual("MyShader/PlasterRoll", shell.GetComponent<Renderer>().sharedMaterial.shader.name);
            }
            other.transform.position = new Vector3(-7, missed.y, -3);
            step(.75f);
            var ball = pair.OrderByDescending(b => b.transform.position.x).First();
            Assert.AreEqual((start.y + .8f) * .5f + 2.5f, ball.transform.position.y, .01f);
            Assert.AreEqual(hp, actor.GetHP());
            Assert.IsTrue(ActiveWarnings().Any(v => v.State.X == missed.x && v.State.Z == missed.z));
            tiles.OnMapUpdate();
            Assert.AreEqual(before, tiles.OwnerAt(cell));
            step(.75f);
            Assert.AreEqual(hp - 1, actor.GetHP());
            Assert.AreEqual(otherHp, other.GetHP());
            Assert.AreEqual(.8f, ball.transform.position.y, .01f);
            Assert.IsTrue(ActiveWarnings().All(v => v.State.Impact));
            var dir = Vector3.ProjectOnPlane(target - start, Vector3.up).normalized;
            var push = actor.transform.position - target;
            Assert.AreEqual(0f, Vector3.Dot(push, dir), .01f);
            Assert.GreaterOrEqual(push.magnitude, .8f + actor.GetComponent<PlayerInputHandler>().radius + .19f);
            tiles.OnMapUpdate();
            Assert.AreEqual(3 - before, tiles.OwnerAt(cell), "躲开后落地格反色");
            var rotation = ball.transform.rotation;
            var landing = ball.transform.position;
            step(.1f);
            Assert.AreEqual(.5f, Vector3.Distance(landing, ball.transform.position), .001f);
            Assert.Greater(Quaternion.Angle(rotation, ball.transform.rotation), 30f);
            Assert.AreEqual(hp - 1, actor.GetHP());
            actor.transform.position = target + dir * 1.5f;
            step(.05f);
            Assert.AreEqual(hp - 2, actor.GetHP(), "脱离后重新走到球前方可再次受伤");
            step(6f);
            Assert.IsEmpty(Stones());
            Assert.IsEmpty(ActiveWarnings());
            actor.transform.position = target;
            other.transform.position = missed;
            Fire();
            Assert.AreEqual(2, Stones().Length);
            Assert.IsTrue(Stones().All(b => pair.Contains(b) && b.GetComponentInChildren<PlasterRollView>().GetComponent<Renderer>().enabled));
            step(1.5f);
            Assert.AreEqual(hp - 3, actor.GetHP(), "池复用时清除旧接触");
            step(6f);
            var noPush = Object.Instantiate(pattern);
            try
            {
                noPush.layers.Single().sidePush = false;
                actor.transform.position = target;
                other.transform.position = missed;
                game.Patterns.Emit(noPush, boss.transform.position, Quaternion.identity, 0, 0);
                step(1.51f);
                for (int i = 0; i < 10; i++) step(.01f);
                Assert.AreEqual(hp - 4, actor.GetHP(), "未能脱离球体时，落地和连续滚动只扣一次血");
                Assert.AreEqual(target, actor.transform.position);
                step(6f);
            }
            finally { Object.Destroy(noPush); }
            game.GameOver(-1);
            yield return WaitForPage("GameOverState", "ReplayBtn");
            Assert.IsEmpty(Object.FindObjectsOfType<PlasterRollView>());
            Assert.IsEmpty(ActiveWarnings());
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
            UseFixedTimeline();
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
                return frame.Bullets.Count(b => b.Model == 21 && b.Team == 0) == 2 && frame.Areas.Count == 2;
            }, "客机收到首轮两颗石膏球", 5);
            Assert.IsTrue(frame.Areas.All(a => !a.Impact && a.Radius == .8f && a.Duration == 1.5f));
            Assert.AreEqual(hp1, demon.GetHP());
            Assert.AreEqual(hp2, angel.GetHP());
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                return frame.Areas.Count == 2 && frame.Areas.All(a => !a.Impact && a.Radius == 1.8f);
            }, "客机收到两名玩家的落月预警圈", 10);
            Assert.AreEqual(hp1 - 1, demon.GetHP(), "石膏落地只造成一次伤害");
            Assert.AreEqual(hp2 - 1, angel.GetHP());
            hp1 = demon.GetHP();
            hp2 = angel.GetHP();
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
                foreach (var area in frame.Areas.Where(a => a.Radius == 1.8f)) seen.Add(area.Id);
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
                foreach (var area in frame.Areas.Where(a => a.Radius == 1.8f)) seen.Add(area.Id);
                return !frame.Areas.Any(a => firstIds.Contains(a.Id));
            }, "第一波回收，第二波继续预警", 3);
            Assert.AreEqual(hp1 - 12, demon.GetHP(), "同一次预警只结算一次");
            yield return Until(() => angel.GetHP() < hp2, "第二波自然重新锁定天使", 4);
            Assert.AreEqual(hp2 - 12, angel.GetHP());
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                foreach (var area in frame.Areas.Where(a => a.Radius == 1.8f)) seen.Add(area.Id);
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
