using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DreamNet;
using NUnit.Framework;
using Script;
using Script.Map;
using Script.PageState;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        [UnityTest] public IEnumerator CameraTilesBounds() => CheckArenaView("BlackAndWhite",
            Rect.MinMaxRect(-12, -6, 12, 10), Rect.MinMaxRect(-11.8f, -4.15f, 11.25f, 9.21f));

        [UnityTest] public IEnumerator CameraRoomBounds() => CheckArenaView("CockroachesSea",
            Rect.MinMaxRect(-9.681f, -4.281f, 10.787f, 9.117f), Rect.MinMaxRect(-9.37f, -3.97f, 10.47f, 8.81f), 0.1f);

        [UnityTest] public IEnumerator CameraDominoBounds() => CheckArenaView("Domino",
            Rect.MinMaxRect(-23, -23, 23, 23), Rect.MinMaxRect(-22.2f, -22.2f, 22.2f, 22.2f));

        [UnityTest] public IEnumerator CameraSummitBounds() => CheckArenaView("Climbing",
            Rect.MinMaxRect(-20, -20, 20, 20), Rect.MinMaxRect(-19.2f, -19.2f, 19.2f, 19.2f));

        private static IEnumerator UseTileEdges()
        {
            var boundary = Object.FindObjectOfType<MapBoundary>();
            Assert.IsNotNull(boundary);
            boundary.padding = Vector2.zero;
            Assert.IsTrue(boundary.Refresh(), boundary.Error);
            yield return null;
        }

        private static Action<Vector3, float> CameraStep(Camera camera)
        {
            var method = typeof(ArenaCameraFollow).GetMethod("Frame", BindingFlags.Instance | BindingFlags.NonPublic);
            return (Action<Vector3, float>)method.CreateDelegate(typeof(Action<Vector3, float>), camera.GetComponent<ArenaCameraFollow>());
        }

        private static Vector3 OnGround(Ray ray, float height = 0f)
        {
            Assert.IsTrue(new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float enter));
            return ray.GetPoint(enter);
        }

        private static Vector3 CameraKick(Camera camera)
        {
            Vector2 pixel = camera.pixelRect.center;
            return camera.ScreenPointToRay(pixel).origin - ArenaCameraFollow.AimRay(camera, pixel).origin;
        }

        private static void CheckCameraCorners(Camera camera, Rect field, float height, int sideX = 0, int sideZ = 0)
        {
            for (int x = 0; x <= 1; x++)
            for (int z = 0; z <= 1; z++)
            {
                var point = OnGround(camera.ViewportPointToRay(new Vector3(x, z, 0f)), height);
                Assert.That(point.x, Is.InRange(field.xMin - 0.015f, field.xMax + 0.015f));
                Assert.That(point.z, Is.InRange(field.yMin - 0.015f, field.yMax + 0.015f));
                if (sideX == x * 2 - 1) Assert.AreEqual(x == 0 ? field.xMin : field.xMax, point.x, 0.015f);
                if (sideZ == z * 2 - 1) Assert.AreEqual(z == 0 ? field.yMin : field.yMax, point.z, 0.015f);
            }
        }

        private IEnumerator CheckArenaView(string map, Rect field, Rect walk, float groundY = 0f)
        {
            var info = new Dictionary<string, string>
            {
                { "mapname", map }, { "charactername", "Light" }, { "soloRace", "1" },
                { "weaponname", "ShotGun3" }, { "bulletname", "NormalBullet" }
            };
            controller.SetState(new BattleState(controller, info), "BattleState");
            yield return Until(() => InBattle, "镜头进入 " + map);
            if (map == "BlackAndWhite") yield return UseTileEdges();
            var camera = Camera.main;
            Assert.IsTrue(camera.orthographic);
            Assert.AreEqual(1, Object.FindObjectsOfType<ArenaCameraFollow>().Length);
            Assert.AreSame(DreamDreamGame.Active.LocalCharacter.transform, camera.GetComponent<ArenaCameraFollow>().Target);
            Assert.Less(camera.transform.position.y, map == "Domino" ? 26f : 22f);
            CheckCameraCorners(camera, field, groundY);
            var step = CameraStep(camera);
            float oldAspect = camera.aspect;
            foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
            {
                camera.aspect = aspect;
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var player = new Vector3(walk.center.x + walk.width * 0.5f * x, 0f, walk.center.y + walk.height * 0.5f * z);
                    step(player, 1f / 60f);
                    CheckCameraCorners(camera, field, groundY);
                    for (int i = 0; i < 90; i++) step(player, 1f / 60f);
                    CheckCameraCorners(camera, field, groundY, x, z);
                    var feet = camera.WorldToViewportPoint(player);
                    Assert.That(feet.x, Is.InRange(0f, 1f));
                    Assert.That(feet.y, Is.InRange(0f, 1f));
                    Assert.LessOrEqual(camera.WorldToViewportPoint(player + Vector3.up * 1.1f).y, 1f, map);
                }
            }
            camera.aspect = oldAspect;
            if (map != "Domino" && map != "Climbing") yield break;
            var wall = GameObject.Find("wall_South");
            Assert.IsTrue(wall.GetComponent<BoxCollider>().enabled);
            Assert.IsFalse(wall.GetComponent<MeshRenderer>().forceRenderingOff);
            camera.GetComponent<ArenaCameraFollow>().enabled = false;
            Assert.IsFalse(wall.GetComponent<MeshRenderer>().forceRenderingOff);
        }

        [UnityTest]
        public IEnumerator CameraFollowsLocalPlayer()
        {
            yield return StartTileDuel();
            yield return UseTileEdges();
            var camera = Camera.main;
            var follow = camera.GetComponent<ArenaCameraFollow>();
            var body = follow.Target.GetComponent<Rigidbody>();
            var step = CameraStep(camera);
            var field = Rect.MinMaxRect(-12, -6, 12, 10);
            CheckCameraCorners(camera, field, 0f, -1, -1);
            var center = new Vector3(0f, 0f, 2f);
            for (int i = 0; i < 90; i++) step(center, 1f / 60f);
            float Advance(int rate)
            {
                for (int i = 0; i < rate / 5; i++) step(center + Vector3.right * 2f, 1f / rate);
                return camera.transform.position.x;
            }
            float low = Advance(30);
            Assert.That(low, Is.InRange(0.1f, 1.99f));
            for (int i = 0; i < 90; i++) step(center, 1f / 60f);
            Assert.AreEqual(low, Advance(120), 0.025f, "不同帧率使用相同跟随时间");
            for (int i = 0; i < 90; i++) step(center + Vector3.right * 2f, 1f / 60f);
            Assert.AreEqual(2f, camera.transform.position.x, 0.002f);
            body.position = follow.Target.position = new Vector3(-11.7f, 0f, 9.2f);
            yield return null;
            CheckCameraCorners(camera, field, 0f, -1, 1);
            body.position = follow.Target.position = new Vector3(11.2f, 0f, 9.2f);
            yield return null;
            CheckCameraCorners(camera, field, 0f, 1, 1);
            var mission = GameObject.Find("Mission").GetComponent<CanvasGroup>();
            yield return Until(() => mission.alpha < 0.25f, "右上角局部淡出", 3f);
            body.position = follow.Target.position = center;
            yield return Until(() => mission.alpha >= 0.999f, "离开后恢复任务面板", 3f);
            follow.enabled = false;
            Assert.IsNull(follow.Target);
            follow.enabled = true;
            yield return null;
            Assert.AreSame(DreamDreamGame.Active.LocalCharacter.transform, follow.Target);
            Assert.AreEqual(center.x, camera.transform.position.x, 0.02f);
        }

        [UnityTest]
        public IEnumerator CameraLocalHitAndAim()
        {
            yield return StartTileDuel();
            yield return UseTileEdges();
            var camera = Camera.main;
            var game = DreamDreamGame.Active;
            var actor = game.LocalCharacter;
            var settings = Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath);
            Assert.IsNotNull(settings);
            var step = CameraStep(camera);
            Vector3 position = actor.transform.position;
            step(position, 0f);
            var still = camera.transform.position;
            Vector2 cursor = camera.pixelRect.center * 0.72f;
            var aim = OnGround(camera.ScreenPointToRay(cursor));
            game.GetCharacters()[1].SetHP(-1);
            actor.SetHP(0);
            step(position, 0f);
            Assert.AreEqual(still, camera.transform.position, "对手受击或本机未扣血时不震动");
            int hp = game.GetHP();
            for (int i = 0; i < 3; i++)
            {
                actor.SetHP(-1);
                step(position, 0f);
                float shift = Vector3.Distance(still, camera.transform.position);
                Assert.Greater(shift, 0.0001f);
                Assert.LessOrEqual(shift, 3f * camera.orthographicSize * settings.hitStrength);
                Assert.Less(Vector3.Distance(aim, OnGround(ArenaCameraFollow.AimRay(camera, cursor))), 0.0001f);
                Assert.Greater(Vector3.Distance(aim, OnGround(camera.ScreenPointToRay(cursor))), 0.0001f);
                CheckCameraCorners(camera, Rect.MinMaxRect(-12, -6, 12, 10), 0f);
            }
            Assert.AreEqual(hp - 3, game.GetHP());
            yield return new WaitForSeconds(settings.hitDuration + 0.05f);
            Assert.Less(CameraKick(camera).magnitude, 0.0001f);
            actor.SetHP(3);
            step(position, 0f);
            Assert.Less(Vector3.Distance(still, camera.transform.position), 0.0001f, "恢复血量不震动");
            actor.SetHP(-1);
            step(position, 0f);
            Assert.Greater(CameraKick(camera).magnitude, 0.0001f);
            float previous = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                step(position, 0f);
                Assert.Less(CameraKick(camera).magnitude, 0.0001f);
            }
            finally { Time.timeScale = previous; }
            step(position, 0f);
            Assert.Less(CameraKick(camera).magnitude, 0.0001f, "恢复对局不重放上次震动");
        }

        private IEnumerator CheckHostCamera()
        {
            var game = DreamDreamGame.Active;
            var camera = Camera.main;
            var player = game.LocalCharacter;
            int hp = game.GetHP();
            var name = GameObject.Find("onlineName1").GetComponent<Text>();
            player.SetHP(-1);
            CameraStep(camera)(player.transform.position, 0f);
            Assert.Greater(CameraKick(camera).magnitude, 0.0001f);
            yield return Until(() => name.text == "我   " + (hp - 1), "房主姓名血量刷新", 5f);
            player.SetHP(1);
            float settle = Time.time + Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath).hitDuration;
            yield return Until(() => Time.time >= settle && name.text == "我   " + hp && CameraKick(camera).magnitude < 0.0001f, "房主恢复血量且镜头回稳", 5f);
        }

        private IEnumerator CheckGuestCamera(Room host, BattleFrame frame)
        {
            var game = DreamDreamGame.Active;
            var camera = Camera.main;
            var step = CameraStep(camera);
            var actor = game.LocalCharacter;
            var name = GameObject.Find("onlineName4").GetComponent<Text>();
            var peer = frame.Actors[1];
            peer.Hp -= 2;
            frame.Actors[1] = peer;
            host.SetSceneFrame(host.Game.Round, frame.Encode());
            yield return Until(() => game.Player(2).GetHP() == peer.Hp, "同步另一名玩家扣血", 5f);
            step(actor.transform.position, 0f);
            Assert.Less(CameraKick(camera).magnitude, 0.0001f, "另一席同角色受伤不震动");
            var local = frame.Actors[3];
            local.Hp = 84;
            frame.Actors[3] = local;
            host.SetSceneFrame(host.Game.Round, frame.Encode());
            yield return Until(() =>
            {
                if (game.GetHP() != 84) return false;
                step(actor.transform.position, 0f);
                Assert.Greater(CameraKick(camera).magnitude, 0.0001f, "四号位收到实际扣血时轻震");
                return true;
            }, "客机收到四号位扣血帧", 5f);
            float settle = Time.time + Resources.Load<BattleCameraSettings>(BattleCameraSettings.ResourcePath).hitDuration;
            yield return Until(() => Time.time >= settle && name.text == "我   84" && CameraKick(camera).magnitude < 0.0001f, "客机姓名与镜头回稳", 5f);
            Assert.IsFalse(actor.IsDead);
            actor.ApplyReplicaHealth(80, true);
            actor.ApplyReplicaHealth(84, true);
            step(actor.transform.position, 0f);
            Assert.Less(CameraKick(camera).magnitude, 0.0001f, "定位快照不产生轻震");
        }
    }
}
