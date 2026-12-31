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
        [TestCase("DominoMaterials/Clockwork", "DominoMaterials/Clockwork/Walnut")]
        [TestCase("CockroachesSeaMaterials/Moonroom", "RoomSoft/SoftFloor")]
        [TestCase("BlackAndWhite/Astrarium", "BlackAndWhite/Astrarium/BlueHour")]
        [TestCase("BlackAndWhite/Astrarium", "BlackAndWhite/Astrarium/Twilight")]
        [TestCase("Climbing", "Climbing/Highland")]
        public void DreamToyCloudsUseGroundOnly(string skyPath, string floorPath)
        {
            const string root = "Prefab/Map/";
            var sky = Resources.Load<Material>(root + skyPath + "/Cloudsea");
            var floor = Resources.Load<Material>(root + floorPath);
            Assert.IsNotNull(sky);
            Assert.IsNotNull(floor);
            Assert.AreEqual("MyShader/DreamToySky", sky.shader.name);
            Assert.AreEqual("MyShader/DreamToy", floor.shader.name);
            Assert.IsTrue(sky.shader.isSupported && floor.shader.isSupported);
            var atlas = sky.GetTexture("_CloudAtlas");
            Assert.IsNotNull(atlas);
            Assert.AreEqual(TextureWrapMode.Repeat, atlas.wrapMode);
            Assert.AreSame(atlas, floor.GetTexture("_CloudAtlas"));
            Assert.IsTrue(floor.IsKeywordEnabled("_TOY_CLOUDS"));
            var motion = floor.GetVector("_CloudMotion");
            var layout = sky.GetVector("_SkyLayout");
            Assert.AreEqual(layout.x, motion.x);
            Assert.AreEqual(layout.w, motion.y);
            Assert.AreEqual(layout.z, motion.z);
            Assert.Greater(motion.w, 0f);
            Assert.LessOrEqual(motion.w, floorPath.StartsWith("BlackAndWhite/") ? 0.04f : 0.18f);
            Assert.IsFalse(Resources.Load<Material>(root + "DominoMaterials/Clockwork/IvorySoft").IsKeywordEnabled("_TOY_CLOUDS"));
        }

        [UnityTest] public IEnumerator CameraTilesBounds() => CheckArenaView("BlackAndWhite",
            Rect.MinMaxRect(-12, -6, 12, 10), Rect.MinMaxRect(-11.8f, -4.15f, 11.25f, 9.21f));

        [UnityTest] public IEnumerator CameraRoomBounds() => CheckArenaView("CockroachesSea",
            Rect.MinMaxRect(-9.681f, -4.281f, 10.787f, 9.117f), Rect.MinMaxRect(-9.37f, -3.97f, 10.47f, 8.81f), 0.1f);

        [UnityTest] public IEnumerator CameraDominoBounds() => CheckArenaView("Domino",
            Rect.MinMaxRect(-23, -23, 23, 23), Rect.MinMaxRect(-22.2f, -22.2f, 22.2f, 22.2f));

        [UnityTest] public IEnumerator CameraSummitBounds() => CheckArenaView("Climbing",
            Rect.MinMaxRect(-20, -20, 20, 20), Rect.MinMaxRect(-19.2f, -19.2f, 19.2f, 19.2f));

        private static IEnumerator UseTileTopDown()
        {
            var arena = MapConfigDatabase.Get("BlackAndWhite").arena;
            var camera = Camera.main;
            var boundary = Object.FindObjectOfType<MapBoundary>();
            camera.transform.rotation = Quaternion.Euler(arena.cameraPitch, 0f, 0f);
            camera.GetComponent<ArenaCameraFollow>().Configure(arena.cameraOffset, boundary, arena.fieldSize);
            yield return null;
            Assert.IsTrue(camera.orthographic);
        }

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
            if (map == "BlackAndWhite")
            {
                Assert.IsFalse(Camera.main.orthographic);
                yield return UseTileTopDown();
                yield return UseTileEdges();
            }
            var camera = Camera.main;
            Assert.AreEqual(1, Object.FindObjectsOfType<ArenaCameraFollow>().Length);
            var follow = camera.GetComponent<ArenaCameraFollow>();
            Assert.AreSame(DreamDreamGame.Active.LocalCharacter.transform, follow.Target);
            if (map == "Domino")
            {
                var room = GameObject.Find("DominoBedroom");
                Assert.IsNotNull(room);
                Assert.IsEmpty(room.GetComponentsInChildren<Collider>());
                Assert.IsNotNull(room.transform.Find("Bed"));
                Assert.IsNotNull(room.transform.Find("WritingDesk"));
                Assert.IsTrue(follow.ThirdPerson);
                Assert.IsFalse(camera.orthographic);
                Assert.Less(Quaternion.Angle(room.transform.rotation, Quaternion.Euler(0, 180, 0)), .1f);
                var config = MapConfigDatabase.Get(map).arena;
                var dealer = GameObject.Find("DreamerHead").transform;
                var viewport = camera.WorldToViewportPoint(dealer.position);
                Assert.Greater(viewport.z, camera.nearClipPlane);
                Assert.That(viewport.x, Is.InRange(.45f, .55f));
                Assert.That(viewport.y, Is.InRange(.05f, .98f));
                Assert.IsTrue(GameObject.Find("wall_South").GetComponent<BoxCollider>().enabled);
                Assert.That(camera.transform.eulerAngles.x, Is.EqualTo(config.thirdPerson.pitch).Within(.1f));
                var renderers = room.GetComponentsInChildren<MeshRenderer>();
                Assert.AreEqual(19, renderers.Length);
                foreach (var renderer in renderers)
                {
                    Assert.IsTrue(renderer.enabled, renderer.name);
                    Assert.IsNotNull(renderer.GetComponent<MeshFilter>().sharedMesh, renderer.name);
                    Assert.IsNotNull(renderer.sharedMaterial.mainTexture, renderer.name);
                    Assert.IsTrue(renderer.sharedMaterial.shader.isSupported, renderer.name);
                }
                var rotate = (Action<Vector2>)typeof(ArenaCameraFollow).GetMethod("RotateOrbit",
                    BindingFlags.Instance | BindingFlags.NonPublic).CreateDelegate(typeof(Action<Vector2>), follow);
                var orbitStep = CameraStep(camera);
                var heading = camera.transform.rotation;
                rotate(new Vector2(90f / config.thirdPerson.sensitivity, 0f));
                for (int i = 0; i < 60; i++) orbitStep(follow.Target.position, 1f / 60f);
                Assert.That(Quaternion.Angle(heading, camera.transform.rotation), Is.EqualTo(90f).Within(.1f));
                Assert.IsTrue(Script.Map.Domino.DominoSkillController.TryGroundAim(camera, out var hit));
                Assert.That(hit.y, Is.EqualTo(groundY).Within(.01f));
                var terminal = Script.Map.Domino.DominoRuleHandler.Current.StandingPieces[0];
                Assert.IsTrue(terminal.IsFinal);
                var terminalCollider = terminal.GetComponent<BoxCollider>();
                var terminalRenderer = terminal.GetComponentInChildren<MeshRenderer>();
                bool wasEnabled = terminalCollider.enabled;
                terminalCollider.enabled = false;
                try
                {
                    var settings = config.thirdPerson;
                    rotate(new Vector2(Mathf.DeltaAngle(camera.transform.eulerAngles.y, 180f) / settings.sensitivity, 0));
                    var nearPiece = terminal.transform.position + Vector3.back * 4f;
                    var pivot = nearPiece + Vector3.up * settings.targetHeight;
                    orbitStep(nearPiece, 1f / 60f);
                    var blockedArm = Vector3.Distance(camera.transform.position, pivot);
                    Assert.That(blockedArm, Is.InRange(2.5f, 3.4f));
                    Assert.Less(camera.transform.position.z, terminalRenderer.bounds.min.z);
                    Assert.Less(Quaternion.Angle(camera.transform.rotation, Quaternion.Euler(settings.pitch, 180f, 0)), .1f);
                    Assert.Less(Vector3.Angle(camera.transform.forward, pivot - camera.transform.position), .1f);
                    Assert.IsTrue(terminalRenderer.enabled);
                    var clear = nearPiece + Vector3.right * 4f;
                    var clearPivot = clear + Vector3.up * settings.targetHeight;
                    orbitStep(clear, 1f / 60f);
                    float recovering = Vector3.Distance(camera.transform.position, clearPivot);
                    Assert.Greater(recovering, blockedArm);
                    Assert.Less(recovering, settings.distance);
                    for (int i = 0; i < 60; i++) orbitStep(clear, 1f / 60f);
                    Assert.That(Vector3.Distance(camera.transform.position, clearPivot), Is.EqualTo(settings.distance).Within(.02f));
                }
                finally
                {
                    terminalCollider.enabled = wasEnabled;
                }
                rotate(new Vector2(0, 1000f));
                orbitStep(follow.Target.position, 1f / 60f);
                Assert.IsFalse(Script.Map.Domino.DominoSkillController.TryGroundAim(camera, out _));
                yield break;
            }
            Assert.IsTrue(camera.orthographic);
            Assert.Less(camera.transform.position.y, 22f);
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
            if (map != "Climbing") yield break;
            var wall = GameObject.Find("wall_South");
            Assert.IsTrue(wall.GetComponent<BoxCollider>().enabled);
            Assert.IsFalse(wall.GetComponent<MeshRenderer>().forceRenderingOff);
            camera.GetComponent<ArenaCameraFollow>().enabled = false;
            Assert.IsFalse(wall.GetComponent<MeshRenderer>().forceRenderingOff);
        }

        [UnityTest]
        public IEnumerator ThirdPersonTurnsWithoutButtonsAndReleasesCursor()
        {
            var originalMouse = UnityEngine.InputSystem.Mouse.current;
            var originalLock = Cursor.lockState;
            bool originalVisible = Cursor.visible;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                yield return StartTileDuel();
                if (!Application.isFocused) Assert.Ignore("鼠标捕获测试需要 Game 视图获得焦点");
                var camera = Camera.main;
                var follow = camera.GetComponent<ArenaCameraFollow>();
                yield return null;
                Assert.IsTrue(follow.Orbiting);
                var before = ArenaCameraFollow.WorldMovement(camera, Vector2.up);
                UnityEngine.InputSystem.InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(100f, 0f));
                yield return null;
                Assert.IsFalse(mouse.rightButton.isPressed);
                var after = ArenaCameraFollow.WorldMovement(camera, Vector2.up);
                Assert.AreEqual(100f * MapConfigDatabase.Get("BlackAndWhite").arena.thirdPerson.sensitivity,
                    Vector2.Angle(before, after), .1f);
                Assert.IsTrue(ArenaCameraFollow.TryAim(camera, Vector2.zero, follow.Target.position, out var aim));
                Assert.Less(Vector3.Distance((aim - follow.Target.position).normalized, new Vector3(after.x, 0f, after.y)), .001f);
                follow.SendMessage("OnApplicationFocus", false);
                Assert.IsFalse(follow.Orbiting);
                Assert.AreEqual(originalLock, Cursor.lockState);
                Assert.AreEqual(originalVisible, Cursor.visible);
                yield return null;
                Assert.IsTrue(follow.Orbiting);
                follow.enabled = false;
                Assert.IsFalse(follow.Orbiting);
                Assert.AreEqual(originalLock, Cursor.lockState);
                Assert.AreEqual(originalVisible, Cursor.visible);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
            }
        }

        [UnityTest]
        public IEnumerator ThirdPersonTileOrbit()
        {
            yield return StartTileDuel();
            yield return UseTileEdges();
            var camera = Camera.main;
            var follow = camera.GetComponent<ArenaCameraFollow>();
            Assert.IsFalse(camera.orthographic);
            Assert.IsTrue(follow.ThirdPerson);
            Assert.AreSame(DreamDreamGame.Active.LocalCharacter.transform, follow.Target);
            var config = MapConfigDatabase.Get("BlackAndWhite").arena.thirdPerson;
            Assert.AreEqual(config.fieldOfView, camera.fieldOfView, .01f);
            var step = CameraStep(camera);
            var rotate = (Action<Vector2>)typeof(ArenaCameraFollow).GetMethod("RotateOrbit",
                BindingFlags.Instance | BindingFlags.NonPublic).CreateDelegate(typeof(Action<Vector2>), follow);
            var center = new Vector3(0, 0, 2);
            var oldAspect = camera.aspect;
            float CheckArm(Vector3 actor)
            {
                var anchor = actor + Vector3.up * config.targetHeight;
                var toAnchor = anchor - camera.transform.position;
                float length = Vector3.Dot(toAnchor, camera.transform.forward);
                Assert.That(length, Is.InRange(-.0001f, config.distance + .0001f));
                Assert.Less((toAnchor - camera.transform.forward * length).magnitude, .0001f);
                if (length >= camera.nearClipPlane)
                {
                    var screen = camera.WorldToViewportPoint(anchor);
                    Assert.AreEqual(.5f, screen.x, .001f);
                    Assert.AreEqual(.5f, screen.y, .001f);
                }
                return length;
            }
            try
            {
                foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
                {
                    camera.aspect = aspect;
                    for (int turn = 0; turn < 4; turn++)
                    {
                        rotate(new Vector2(90f / config.sensitivity, 0));
                        var move = ArenaCameraFollow.WorldMovement(camera, Vector2.up);
                        Assert.IsTrue(ArenaCameraFollow.TryAim(camera, camera.pixelRect.min, center, out var aim));
                        for (int i = 0; i < 90; i++) step(center, 1f / 60f);
                        Vector3 ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                        Assert.Less(Vector2.Distance(move, new Vector2(ahead.x, ahead.z)), .001f);
                        Assert.AreEqual(1f, ArenaCameraFollow.WorldMovement(camera, Vector2.right).magnitude, .001f);
                        Assert.Less(Vector3.Distance(ahead, (aim - center).normalized), .001f);
                        Assert.IsTrue(ArenaCameraFollow.TryAim(camera, camera.pixelRect.max, center, out var other));
                        Assert.Less(Vector3.Distance(aim, other), .001f);
                        foreach (float x in new[] { -11.7f, 11.2f })
                        foreach (float z in new[] { -4.1f, 9.2f })
                        {
                            var actor = new Vector3(x, 0, z);
                            var rotation = camera.transform.rotation;
                            step(actor, 1f / 60f);
                            float arm = CheckArm(actor);
                            Assert.Less(Quaternion.Angle(rotation, camera.transform.rotation), .1f);
                            Assert.AreEqual(config.fieldOfView, camera.fieldOfView, .01f);
                            var eye = camera.transform.position;
                            Assert.That(eye.x, Is.InRange(-12f + config.collisionRadius - .001f, 12f - config.collisionRadius + .001f));
                            Assert.That(eye.z, Is.InRange(-6f + config.collisionRadius - .001f, 10f - config.collisionRadius + .001f));
                            if (ahead.x > .99f && x < 0f)
                            {
                                Assert.Less(arm, camera.nearClipPlane);
                                Assert.Less(eye.y, config.targetHeight + camera.nearClipPlane);
                            }
                        }
                    }
                }
                step(center, 1f / 60f);
                rotate(Vector2.up * 4000f);
                step(center, 1f / 60f);
                var custom = new MapArenaConfig.OrbitSettings { minPitch = 42f, maxPitch = -25f };
                Assert.AreEqual(-25f, custom.ClampPitch(-60f));
                Assert.AreEqual(42f, custom.ClampPitch(80f));
                Assert.AreEqual(0f, custom.ClampPitch(0f));
                Assert.AreEqual(-5f, config.minPitch);
                Assert.AreEqual(60f, config.maxPitch);
                Assert.AreEqual(30f, config.pitch);
                Assert.AreEqual(config.minPitch, Mathf.DeltaAngle(0f, camera.transform.eulerAngles.x), .1f);
                CheckArm(center);
                foreach (float x in new[] { 0f, 1f })
                    foreach (float y in new[] { 0f, 1f })
                        Assert.Greater(camera.ViewportToWorldPoint(new Vector3(x, y, camera.nearClipPlane)).y, 0f);
                float minPitch = config.minPitch;
                try
                {
                    config.minPitch = -35f;
                    rotate(Vector2.up * 4000f);
                    step(center, 1f / 60f);
                    Assert.AreEqual(-35f, Mathf.DeltaAngle(0f, camera.transform.eulerAngles.x), .1f);
                    Assert.Less(CheckArm(center), config.distance);
                    Assert.GreaterOrEqual(camera.transform.position.y, config.collisionRadius - .001f);
                }
                finally { config.minPitch = minPitch; }
                rotate(Vector2.zero);
                step(center, 1f / 60f);
                var horizon = camera.ViewportToScreenPoint(new Vector3(.5f, .99f, 0f));
                Assert.IsTrue(ArenaCameraFollow.TryAim(camera, horizon, center, out var farAim));
                Assert.That(Vector3.Distance(farAim, center), Is.InRange(1f, 60f));
                rotate(Vector2.down * 4000f);
                step(center, 1f / 60f);
                Assert.AreEqual(config.maxPitch, Mathf.DeltaAngle(0f, camera.transform.eulerAngles.x), .1f);
                rotate(Vector2.up * ((config.maxPitch - config.pitch) / config.sensitivity));
                for (int i = 0; i < 100; i++) step(center, 1f / 60f);
                var before = camera.transform.position;
                var beforeRotation = camera.transform.rotation;
                var pivot = center + Vector3.up * config.targetHeight;
                var blocker = new GameObject("CameraTestObstacle") { layer = 7 };
                var obstacle = blocker.AddComponent<BoxCollider>();
                try
                {
                    blocker.transform.position = Vector3.Lerp(pivot, before, .65f);
                    Physics.SyncTransforms();
                    step(center, 1f / 60f);
                    float shortened = CheckArm(center);
                    Assert.Greater(shortened, camera.nearClipPlane);
                    Assert.Less(shortened, Vector3.Distance(blocker.transform.position, pivot));
                    Assert.Less(camera.transform.position.y, before.y);
                    Assert.Less(Quaternion.Angle(beforeRotation, camera.transform.rotation), .1f);
                    blocker.transform.rotation = beforeRotation;
                    blocker.transform.position = pivot - camera.transform.forward * (.5f + config.collisionRadius + .08f);
                    Physics.SyncTransforms();
                    step(center, 1f / 60f);
                    float close = CheckArm(center);
                    Assert.Less(close, camera.nearClipPlane);
                    Assert.Less(Quaternion.Angle(beforeRotation, camera.transform.rotation), .1f);
                    Assert.AreEqual(config.fieldOfView, camera.fieldOfView, .01f);
                    obstacle.enabled = false;
                    step(center, 1f / 60f);
                    float previous = CheckArm(center);
                    Assert.Greater(previous, close);
                    Assert.Greater(Vector3.Distance(camera.transform.position, before), .1f);
                    for (int i = 0; i < 100; i++)
                    {
                        step(center, 1f / 60f);
                        float current = CheckArm(center);
                        Assert.GreaterOrEqual(current, previous - .0001f);
                        Assert.Less(Quaternion.Angle(beforeRotation, camera.transform.rotation), .1f);
                        previous = current;
                    }
                    Assert.Less(Vector3.Distance(before, camera.transform.position), .001f);
                }
                finally { Object.Destroy(blocker); }
                var board = Object.FindObjectOfType<MapBoundary>().transform.Find("PorcelainBoard");
                Assert.IsNotNull(board);
                var reflection = board.GetComponent("PorcelainReflection");
                Assert.IsNotNull(reflection);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var hide = reflection.GetType().GetMethod("HidePanels", flags);
                var restore = reflection.GetType().GetMethod("Restore", flags);
                try
                {
                    camera.transform.position = new Vector3(-11.7f, before.y, 9.7f);
                    hide.Invoke(reflection, new object[] { camera });
                    foreach (var side in new[] { "Left", "Right", "Front", "Back" })
                    {
                        var wall = board.Find(side).GetComponent<Renderer>();
                        Assert.IsTrue(wall.enabled && !wall.forceRenderingOff, side);
                    }
                }
                finally
                {
                    restore.Invoke(reflection, new object[] { default(UnityEngine.Rendering.ScriptableRenderContext), camera });
                    camera.transform.position = before;
                }
                var cursor = camera.pixelRect.center;
                var stillAim = OnGround(ArenaCameraFollow.AimRay(camera, cursor));
                DreamDreamGame.Active.LocalCharacter.SetHP(-1);
                step(center, 0f);
                Assert.Greater(Vector3.Distance(before, camera.transform.position), .0001f);
                Assert.Less(Vector3.Distance(stillAim, OnGround(ArenaCameraFollow.AimRay(camera, cursor))), .001f);
            }
            finally { camera.aspect = oldAspect; }
            yield return UseTileTopDown();
            Assert.IsFalse(follow.Orbiting);
            Assert.AreEqual(Vector2.up, ArenaCameraFollow.WorldMovement(camera, Vector2.up));
            step(center, 1f / 60f);
            var goal = center + Vector3.right * 2f;
            Assert.IsTrue(ArenaCameraFollow.TryAim(camera, camera.WorldToScreenPoint(goal), center, out var topAim));
            Assert.Less(Vector3.Distance(goal, topAim), .02f);
        }

        [UnityTest]
        public IEnumerator CameraFollowsLocalPlayer()
        {
            yield return StartTileDuel();
            yield return UseTileTopDown();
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
            yield return UseTileTopDown();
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
