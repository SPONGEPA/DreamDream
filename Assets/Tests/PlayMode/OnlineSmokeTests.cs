using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DreamNet;
using NUnit.Framework;
using Script;
using Script.Charactor;
using Script.Charactor.Pattern;
using Script.Dreamer;
using Script.Map;
using Script.Map.BlackAndWhite;
using Script.Map.Domino;
using Script.PageState;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        private readonly List<Room> peers = new List<Room>();
        private SceneStateController controller;
        private OnlineView view;
        private bool originalBackground;
        private float originalTimeScale;

        [SetUp]
        public void SetUp()
        {
            originalBackground = Application.runInBackground;
            originalTimeScale = Time.timeScale;
            Time.timeScale = 1;
            controller = new SceneStateController();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            controller?.SetState(null, null);
            foreach (var peer in peers) peer.Dispose();
            peers.Clear();
            if (view != null)
            {
                view.Shutdown();
                Object.Destroy(view.gameObject);
            }
            if (DreamDreamGame.Active != null) DreamDreamGame.Active.Release();
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalBackground;
            yield return null;
            if (SceneManager.GetActiveScene().name == "BattleState")
                yield return SceneManager.LoadSceneAsync("MainMenuState");
        }

        private Room Peer()
        {
            var peer = new Room(message => Debug.Log(message), true);
            peers.Add(peer);
            return peer;
        }

        private IEnumerator Until(Func<bool> condition, string step, float timeout = 25f)
        {
            double end = Time.realtimeSinceStartupAsDouble + timeout;
            do
            {
                foreach (var peer in peers) peer.Pump(Time.unscaledDeltaTime, default);
                controller.StateUpdate();
                if (condition()) yield break;
                yield return null;
            } while (Time.realtimeSinceStartupAsDouble < end);
            Assert.Fail($"{step}；场景 {SceneManager.GetActiveScene().name}，房间 {view?.Room?.Game?.State}，{view?.Room?.Error}");
        }

        private static void ClickMenu(string key)
        {
            Canvas.ForceUpdateCanvases();
            var item = GameObject.Find(key);
            Assert.IsNotNull(item, key);
            var button = item.GetComponent<Button>();
            Assert.IsTrue(button != null && button.IsInteractable(), key);
            var rect = button.GetComponent<RectTransform>();
            var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var events = UnityEngine.EventSystems.EventSystem.current;
            Assert.IsNotNull(events, key + " 缺少事件系统");
            var data = new UnityEngine.EventSystems.PointerEventData(events) { position = point };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, key + " 不可点击");
            Assert.AreSame(button, hits[0].gameObject.GetComponentInParent<Button>(), key + " 被遮挡");
            button.OnPointerClick(data);
        }

        private IEnumerator WaitForPage(string scene, string marker)
        {
            yield return Until(() => SceneManager.GetActiveScene().name == scene && GameObject.Find(marker) != null, scene + " 菜单");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var menu = GameObject.Find("DreamMenu");
            Assert.IsNotNull(menu, scene);
            foreach (var button in menu.GetComponentsInChildren<Button>())
            {
                var corners = new Vector3[4];
                button.GetComponent<RectTransform>().GetWorldCorners(corners);
                Assert.IsTrue(corners.All(p => p.x >= -1 && p.y >= -1 && p.x <= Screen.width + 1 && p.y <= Screen.height + 1),
                    $"{scene}/{button.name} 超出屏幕 {Screen.width}x{Screen.height}");
            }
            foreach (var text in menu.GetComponentsInChildren<Text>())
                Assert.IsTrue(text.font != null && !text.raycastTarget, text.name);
        }

        private static IEnumerator SelectCard(string key, int compactSteps)
        {
            yield return null;
            bool compact = GameObject.Find(key) == null;
            int clicks = compact ? compactSteps : 1;
            for (int i = 0; i < clicks; i++)
            {
                ClickMenu(compact ? "NextOption" : key);
                yield return null;
            }
        }

        [TestCase("Button", "Back")]
        [TestCase("PrimaryButton", "Berry")]
        [TestCase("ModeButton", "Soda")]
        [TestCase("ButtonBase", "Tab")]
        [TestCase("ReadyCard", "Rim")]
        [TestCase("PickCardCharacter", "Rim")]
        [TestCase("PickCardHorizontal", "Rim")]
        [TestCase("PickCardVertical", "Rim")]
        public void ToyMenuButtonsKeepTheirHitArea(string part, string skin)
        {
            var prefab = Resources.Load<GameObject>("UI/DreamMenu/Parts/" + part);
            Assert.IsNotNull(prefab);
            var button = prefab.GetComponent<Button>();
            var image = prefab.GetComponent<Image>();
            Assert.AreSame(image, button.targetGraphic);
            Assert.IsTrue(image.raycastTarget);
            Assert.AreEqual(Image.Type.Sliced, image.type);
            Assert.AreEqual(skin, image.sprite.name);
            Assert.Greater(image.sprite.border.x, 0);
            Assert.IsTrue(prefab.GetComponents<BaseMeshEffect>().Any(effect => effect.GetType().Name == "DreamToyButton"));
            Assert.IsFalse(prefab.GetComponentsInChildren<Graphic>(true).Any(g => g != image && g.raycastTarget));
        }

        private static void CheckMenuBackdrop(string expected)
        {
            var page = GameObject.Find("DreamMenu").transform;
            var sky = page.parent.Find("Sky").GetComponent<Image>();
            Assert.IsNotNull(sky);
            Assert.IsTrue(sky.isActiveAndEnabled);
            Assert.IsFalse(sky.raycastTarget);
            Assert.Less(sky.transform.GetSiblingIndex(), page.GetSiblingIndex());
            Assert.AreSame(Resources.Load<Sprite>("UI/DreamMenu/Toy/" + expected), sky.sprite);
            Assert.AreEqual(AspectRatioFitter.AspectMode.EnvelopeParent, sky.GetComponent<AspectRatioFitter>().aspectMode);
            Canvas.ForceUpdateCanvases();
            var bounds = sky.rectTransform.rect;
            var parent = ((RectTransform)page.parent).rect;
            Assert.GreaterOrEqual(bounds.width + .01f, parent.width);
            Assert.GreaterOrEqual(bounds.height + .01f, parent.height);
            Assert.AreEqual(16f / 9, bounds.width / bounds.height, .001f);
            var renderer = sky.GetComponent<CanvasRenderer>();
            Assert.IsNotNull(renderer);
            Assert.IsFalse(renderer.cull);
            Assert.Greater(renderer.GetInheritedAlpha(), .99f);
            var mesh = renderer.GetMesh();
            Assert.IsNotNull(mesh);
            Assert.GreaterOrEqual(mesh.vertexCount, 4);
        }

        [TestCase("PopSky", 1600, 900)]
        [TestCase("PopSoda", 1600, 900)]
        [TestCase("PopOrbit", 1600, 900)]
        [TestCase("StandGlow", 512, 512)]
        [TestCase("StarGate", 1380, 1000)]
        [TestCase("CloudStand", 540, 118)]
        public void ToyShowcaseSpritesImportAtDesignSize(string asset, int width, int height)
        {
            var sprite = Resources.Load<Sprite>("UI/DreamMenu/Toy/" + asset);
            Assert.IsNotNull(sprite);
            Assert.AreEqual(new Vector2(width, height), sprite.rect.size);
        }

        [TestCase("CurrentHP")]
        [TestCase("CurrentSan")]
        public void ToyMetersKeepTheirSliderFill(string meter)
        {
            var panel = Resources.Load<GameObject>("UI/DreamMenu/BattlePanel");
            var slider = panel.GetComponentsInChildren<Slider>(true).Single(s => s.name == meter);
            var fill = slider.fillRect.GetComponent<Image>();
            Assert.AreEqual(Image.Type.Sliced, fill.type);
            Assert.AreEqual("HudGel", fill.sprite.name);
            Assert.IsFalse(fill.raycastTarget);
            var track = slider.GetComponentsInChildren<Image>(true).Single(i => i.name == "Background");
            Assert.AreEqual("HudTrack", track.sprite.name);
            Assert.AreEqual(Image.Type.Sliced, track.type);
            Assert.IsFalse(track.raycastTarget);
            Assert.IsFalse(slider.interactable);
            Assert.AreEqual(0f, slider.value);
            Assert.AreEqual(meter == "CurrentHP" ? 24f : 18f, slider.fillRect.parent.GetComponent<RectTransform>().rect.height);
        }

        [NUnit.Framework.Test]
        public void GenericLightPanelsUpdateAndRespectCapacity()
        {
            var room = new GameObject("PanelTestRoom");
            var group = new GameObject("LightPanels").transform;
            group.SetParent(room.transform, false);
            var board = new GameObject("TestBoard");
            board.transform.SetParent(room.transform, false);
            var lamp = new Material(Shader.Find("MyShader/LightPanel"));
            try
            {
                var type = typeof(BlackAndWhiteRuleHandler).Assembly.GetType("Script.Map.BlackAndWhite.PorcelainReflection", true);
                var collector = board.AddComponent(type);
                var surface = board.AddComponent<MeshRenderer>();
                var tile = Resources.Load<Material>("Prefab/Map/BlackAndWhite/TileWhite");
                surface.sharedMaterial = tile;
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                type.GetMethod("Initialize", flags).Invoke(collector, new object[] { Vector3.zero, tile });
                type.GetMethod("Bind", flags).Invoke(collector, new object[] { surface });
                var update = type.GetMethod("UpdatePanels", flags);
                var block = new MaterialPropertyBlock();
                void CheckCount(int expected)
                {
                    update.Invoke(collector, null);
                    surface.GetPropertyBlock(block);
                    Assert.AreEqual((float)expected, block.GetFloat("_PanelCount"));
                    Assert.IsNotNull(block.GetTexture("_ReflectedTiles"));
                }
                CheckCount(0);
                var first = new GameObject("AnyName").AddComponent<MeshRenderer>();
                first.transform.SetParent(group, false);
                first.sharedMaterial = tile;
                CheckCount(0);
                first.sharedMaterial = lamp;
                CheckCount(1);
                var copy = Object.Instantiate(first, group);
                CheckCount(2);
                copy.transform.position = new Vector3(3, 7, 4);
                lamp.SetFloat("_Intensity", 2f);
                lamp.SetFloat("_Softness", .75f);
                lamp.SetColor("_BaseColor", Color.green);
                CheckCount(2);
                Assert.AreEqual(new Vector4(3, 7, 4, 2), block.GetVectorArray("_PanelPoses")[1]);
                Assert.AreEqual(new Vector4(0, 1, 0, .75f), block.GetVectorArray("_PanelTints")[0]);
                first.enabled = false;
                CheckCount(1);
                copy.gameObject.SetActive(false);
                CheckCount(0);
                copy.gameObject.SetActive(true);
                first.enabled = true;
                lamp.SetFloat("_Intensity", 0f);
                CheckCount(0);
                lamp.SetFloat("_Intensity", 1f);
                for (int i = 0; i < 7; i++) Object.Instantiate(first, group);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[PorcelainReflection\] 灯板超过 8 块"));
                CheckCount(8);
                CheckCount(8);
                group.gameObject.SetActive(false);
                CheckCount(0);
            }
            finally
            {
                Object.Destroy(room);
                Object.Destroy(lamp);
            }
        }

        private static Component HudBinding(GameObject root) =>
            root.GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "BattlePanel");

        private static T HudField<T>(Component panel, string name) =>
            (T)panel.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);

        [Test]
        public void ToyPlayerMetersDistinguishWaitingEmptyAndLowHealth()
        {
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/DreamMenu/BattlePanel"));
            var ui = new Script.IManager.PlayerInfoUI(null);
            try
            {
                var binding = HudBinding(root);
                var panel = (hpPercent: HudField<Text>(binding, "hpPercent"), sanPercent: HudField<Text>(binding, "sanPercent"),
                    lowHealth: HudField<Image>(binding, "lowHealth"), damageTrail: HudField<Image>(binding, "damageTrail"));
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var sliders = root.GetComponentsInChildren<Slider>(true);
                var hp = sliders.Single(s => s.name == "CurrentHP");
                var san = sliders.Single(s => s.name == "CurrentSan");
                var fill = hp.fillRect.GetComponent<Image>();
                var normal = fill.color;
                void Bind(int initial, float max) => ui.GetType().GetMethod("BindMeters", flags)
                    .Invoke(ui, new object[] { hp, san, initial, max });
                Bind(80, 0);
                ui.SetSan_UI(50);
                Assert.AreEqual("—", panel.sanPercent.text);
                Assert.AreEqual(0, san.value);
                Bind(80, 120);
                Assert.AreEqual("—", panel.sanPercent.text);
                ui.SetSan_UI(0);
                Assert.AreEqual("0%", panel.sanPercent.text);
                ui.SetSan_UI(60);
                Assert.AreEqual(.5f, san.value);
                Assert.AreEqual("50%", panel.sanPercent.text);
                ui.SetHP_UI(24);
                Assert.AreEqual(.3f, hp.value, .001f);
                Assert.AreEqual("30%", panel.hpPercent.text);
                Assert.IsTrue(panel.lowHealth.gameObject.activeSelf);
                Assert.IsTrue(panel.damageTrail.enabled);
                Assert.AreEqual(new Color32(255, 66, 104, 255), (Color32)fill.color);
                ui.GetType().GetMethod("UpdateHealthEffects", flags).Invoke(ui, new object[] { .26f });
                Assert.AreEqual(new Color32(255, 97, 127, 255), (Color32)fill.color);
                Assert.IsFalse(panel.damageTrail.enabled);
                ui.SetHP_UI(12);
                ui.SetHP_UI(0);
                Assert.AreEqual(0, hp.value);
                Assert.IsFalse(panel.lowHealth.gameObject.activeSelf);
                Assert.IsFalse(panel.damageTrail.enabled);
                ui.SetHP_UI(80);
                Assert.AreEqual("100%", panel.hpPercent.text);
                Assert.AreEqual(normal, fill.color);
                Bind(0, 0);
                Assert.AreEqual("—", panel.hpPercent.text);
                Assert.AreEqual(0, hp.value);
            }
            finally
            {
                ui.Release();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ToyMissionKeepsProgressIndependent()
        {
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/DreamMenu/BattlePanel"));
            try
            {
                var binding = HudBinding(root);
                var panel = (emblem: HudField<Image>(binding, "emblem"), dawn: HudField<Sprite>(binding, "dawn"),
                    dusk: HudField<Sprite>(binding, "dusk"), hpPercent: HudField<Text>(binding, "hpPercent"),
                    sanPercent: HudField<Text>(binding, "sanPercent"), progress: HudField<Text>(binding, "progress"),
                    progressBox: HudField<GameObject>(binding, "progressBox"), dominoBox: HudField<GameObject>(binding, "dominoBox"));
                var open = binding.GetType().GetMethod("Open", BindingFlags.Instance | BindingFlags.NonPublic);
                open.Invoke(binding, new object[] { "BlackAndWhite" });
                var mission = panel.progressBox.transform.parent.Find("Mission");
                Assert.IsNotNull(mission.GetComponent<CanvasGroup>());
                Assert.IsNotNull(panel.emblem.transform.parent.GetComponent<CanvasGroup>());
                Assert.AreEqual("HudDawn", panel.dawn.name);
                Assert.AreEqual("HudDusk", panel.dusk.name);
                Assert.AreSame(panel.emblem.transform.parent, panel.hpPercent.transform.parent);
                Assert.AreSame(panel.emblem.transform.parent, panel.sanPercent.transform.parent);
                Assert.AreSame(panel.progressBox.transform.parent, panel.progress.transform.parent);
                Assert.IsTrue(panel.progress.enabled && panel.progressBox.activeSelf);
                foreach (var image in root.GetComponentsInChildren<Image>(true))
                    if (image.sprite != null && image.sprite.name.StartsWith("Hud"))
                    {
                        Assert.IsFalse(image.raycastTarget, image.name);
                        Assert.IsNotNull(image.GetComponent<CanvasRenderer>(), image.name);
                    }
                Assert.AreEqual("HudMission", mission.Find("MissionFlag").GetComponent<Image>().sprite.name);
                Assert.AreEqual("HudObjective", mission.Find("ObjectiveStar").GetComponent<Image>().sprite.name);
                var intro = mission.Find("mapIntroduceUI").GetComponent<RectTransform>();
                var goal = mission.Find("missionIntroduceUI").GetComponent<RectTransform>();
                Assert.Greater(intro.anchoredPosition.y - intro.rect.height, goal.anchoredPosition.y);
                open.Invoke(binding, new object[] { "Domino" });
                Assert.IsFalse(panel.progress.enabled);
                Assert.IsFalse(panel.progressBox.activeSelf);
                Assert.IsTrue(panel.dominoBox.activeSelf);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ToySkillMeterFollowsCooldownAndHidesUnusedKey()
        {
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/DreamMenu/BattlePanel"));
            try
            {
                var panel = HudBinding(root);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var update = panel.GetType().GetMethod("ShowCooldown", flags);
                var icon = HudField<Image>(panel, "skillIcon");
                var fill = HudField<Image>(panel, "cooldownFill");
                var key = HudField<Text>(panel, "keyLabel");
                var skill = HudField<Sprite>(panel, "purify");
                void Show(float left, bool enabled) => update.Invoke(panel, new object[]
                    { skill, left, 10f, enabled, update.GetParameters()[4].DefaultValue });
                Show(0, true);
                Assert.AreSame(skill, icon.sprite);
                Assert.AreEqual("Q", key.text);
                Assert.AreEqual(1f, fill.rectTransform.anchorMax.x);
                Assert.AreEqual(0f, HudField<float>(panel, "pulse"));
                Show(10, true);
                Assert.AreEqual(0f, fill.rectTransform.anchorMax.x);
                Show(4, true);
                Assert.AreEqual(.6f, fill.rectTransform.anchorMax.x, .001f);
                Show(0, true);
                Assert.Greater(HudField<float>(panel, "pulse"), 0f);
                Show(2, true);
                Show(0, false);
                Assert.IsFalse(key.enabled);
                Assert.IsFalse(fill.enabled);
                Show(0, true);
                Assert.AreEqual(0f, HudField<float>(panel, "pulse"));
                Assert.AreEqual(Vector3.one, icon.transform.localScale);
                Assert.AreEqual("HudWatch", HudField<Image>(panel, "clockIcon").sprite.name);
                Assert.AreEqual("HudChain", HudField<Image>(panel, "chainIcon").sprite.name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ToyPlatesFollowNamesAndHideOffscreen()
        {
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/DreamMenu/BattlePanel"));
            try
            {
                var panel = HudBinding(root);
                var plates = HudField<System.Array>(panel, "onlinePlates");
                Assert.AreEqual(4, plates.Length);
                for (int i = 0; i < plates.Length; i++)
                {
                    var plate = plates.GetValue(i);
                    var name = root.transform.Find("BattlePanel/onlineName" + (i + 1)).GetComponent<Text>();
                    var back = name.transform.parent.Find(name.name + "Plate").GetComponent<Image>();
                    Assert.IsFalse(back.gameObject.activeSelf);
                    Assert.IsFalse(name.supportRichText);
                    var place = plate.GetType().GetMethod("Place", BindingFlags.Instance | BindingFlags.NonPublic);
                    var badge = HudField<Sprite>(panel, "dusk");
                    void Show(bool dead) => place.Invoke(plate, new object[] { name, badge, dead, Color.white });
                    name.text = "P4  一二三四五六七八九十   100";
                    name.enabled = true;
                    name.rectTransform.anchoredPosition = new Vector2(120, -70);
                    Show(false);
                    Assert.IsTrue(back.gameObject.activeSelf);
                    Assert.AreEqual(-70f, back.rectTransform.anchoredPosition.y);
                    Assert.AreSame(badge, back.transform.GetChild(0).GetComponent<Image>().sprite);
                    float width = back.rectTransform.sizeDelta.x;
                    name.text = "我 · 倒地";
                    Show(true);
                    Assert.Less(back.rectTransform.sizeDelta.x, width);
                    name.text = "我   84";
                    Show(false);
                    Assert.AreEqual("我   84", name.text);
                    name.enabled = false;
                    Show(false);
                    Assert.IsFalse(back.gameObject.activeSelf);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [TestCase(true, 0, 1, "Draw")]
        [TestCase(false, 0, 1, "Loss")]
        [TestCase(false, 1, 1, "Win")]
        [TestCase(false, 1, 2, "Loss")]
        [TestCase(false, 2, 1, "Loss")]
        [TestCase(false, 2, 2, "Win")]
        [TestCase(false, 2, 0, "Neutral")]
        public void ToyResultUsesLocalSide(bool draw, int winner, int local, string expected)
        {
            var method = typeof(Script.SelectPage.ResultView).GetMethod("Classify", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.AreEqual(expected, method.Invoke(null, new object[] { draw, winner, local }).ToString());
        }

        [TestCase("94", 94, false, "")]
        [TestCase("4 / 15", 4, false, " / 15")]
        [TestCase("0 / 15", 0, false, " / 15")]
        [TestCase("12 只", 12, false, " 只")]
        [TestCase("7.5 秒", 75, true, " 秒")]
        [TestCase("已触发连锁", -1, false, "")]
        [TestCase("已开始倒下", -1, false, "")]
        public void ToyResultPreservesStatFormats(string text, int expected, bool seconds, string suffix)
        {
            if (seconds) text = 7.5f.ToString("0.0") + suffix;
            var parse = typeof(Script.SelectPage.ResultView).GetMethod("ParseStat", BindingFlags.Static | BindingFlags.NonPublic);
            object[] args = { text, 0, false, null };
            Assert.AreEqual(expected >= 0, parse.Invoke(null, args));
            if (expected < 0) return;
            Assert.AreEqual(expected, args[1]);
            Assert.AreEqual(seconds, args[2]);
            Assert.AreEqual(suffix, args[3]);
        }

        private static void CheckToyButtonDepth(BaseMeshEffect effect, float expected)
        {
            using var mesh = new VertexHelper();
            mesh.AddVert(Vector3.zero, Color.white, Vector2.zero);
            effect.ModifyMesh(mesh);
            UIVertex vertex = default;
            mesh.PopulateUIVertex(ref vertex, 0);
            Assert.AreEqual(expected, vertex.position.y, .01f);
            Assert.Greater(mesh.currentVertCount, 1);
        }

        [UnityTest]
        public IEnumerator MenuBindingPreservesAuthoredLayout()
        {
            yield return SceneManager.LoadSceneAsync("MainMenuState");
            var scene = SceneManager.GetActiveScene();
            var root = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<CanvasGroup>(true))
                .Single(group => group.name == "DreamMenu");
            var button = root.GetComponentsInChildren<Button>(true).Single(b => b.name == "StartGameBtn");
            var rect = (RectTransform)button.transform;
            var caption = button.transform.Find("Action").GetComponent<Text>();
            var position = rect.anchoredPosition + new Vector2(-12, 6);
            var size = rect.sizeDelta + new Vector2(8, 2);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            caption.text = "继续入梦";
            caption.color = Color.yellow;
            bool inspectorAction = false;
            button.onClick.AddListener(() => inspectorAction = true);
            controller.SetState(new MainMenuState(controller), null);
            yield return WaitForPage("MainMenuState", "Welcome");
            Assert.AreSame(root.gameObject, GameObject.Find("DreamMenu"));
            Assert.AreSame(button.gameObject, GameObject.Find("StartGameBtn"));
            Assert.AreEqual(position, rect.anchoredPosition);
            Assert.AreEqual(size, rect.sizeDelta);
            Assert.AreEqual("继续入梦", caption.text);
            Assert.AreEqual(Color.yellow, caption.color);
            Assert.AreEqual("Berry", button.image.sprite.name);
            var effect = button.GetComponents<BaseMeshEffect>().Single(e => e.GetType().Name == "DreamToyButton");
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            ((UnityEngine.EventSystems.IPointerEnterHandler)effect).OnPointerEnter(pointer);
            ((UnityEngine.EventSystems.IPointerDownHandler)effect).OnPointerDown(pointer);
            yield return null;
            yield return new WaitForSecondsRealtime(.09f);
            CheckToyButtonDepth(effect, -3);
            ((UnityEngine.EventSystems.IPointerUpHandler)effect).OnPointerUp(pointer);
            yield return null;
            yield return new WaitForSecondsRealtime(.15f);
            CheckToyButtonDepth(effect, 0);
            ((UnityEngine.EventSystems.IPointerExitHandler)effect).OnPointerExit(pointer);
            Assert.AreEqual(position, rect.anchoredPosition);
            Assert.AreEqual(size, rect.sizeDelta);
            Assert.IsFalse(inspectorAction);
            ClickMenu("StartGameBtn");
            Assert.IsTrue(inspectorAction);
            yield return WaitForPage("SelectState", "Guide");
        }

        [Test]
        public void ToyLobbySeatSeparatesHostLocalAndReady()
        {
            var prefab = Resources.Load<GameObject>("UI/DreamMenu/Parts/LobbySeat");
            var seat = Object.Instantiate(prefab).GetComponent<LobbySeat>();
            try
            {
                var refresh = typeof(LobbySeat).GetMethod("Refresh", BindingFlags.NonPublic | BindingFlags.Instance);
                int descriptions = 0;
                Func<Runner, string> describe = p => { descriptions++; return $"{p.CharacterId}/{p.WeaponId}"; };
                void Show(Runner player) => refresh.Invoke(seat, new object[] { player, 2, describe });

                Show(new Runner { Id = 1, Name = "旅梦人", Team = Side.Angel });
                Assert.AreEqual("房主", seat.Status.text);
                Assert.AreEqual("LobbyCrown", seat.StatusBadge.sprite.name);
                Assert.IsFalse(seat.LocalFrame.activeSelf);
                Assert.AreEqual("HudDawn", seat.TeamBadge.sprite.name);
                var guest = new Runner { Id = 2, Name = "一二三四五六七八九十" };
                Show(guest);
                Assert.IsTrue(seat.LocalFrame.activeInHierarchy);
                StringAssert.EndsWith("我", seat.Nickname.text);
                Assert.IsFalse(seat.TeamBadge.enabled);
                Assert.AreEqual("LobbyIdle", seat.StatusBadge.sprite.name);
                guest.Team = Side.Demon;
                guest.Ready = true;
                Show(guest);
                Assert.IsTrue(seat.TeamBadge.enabled);
                Assert.AreEqual("HudDusk", seat.TeamBadge.sprite.name);
                Assert.AreEqual("LobbyReady", seat.StatusBadge.sprite.name);
                Assert.AreEqual("已准备", seat.Status.text);
                Show(new Runner { Id = 2, Name = guest.Name, Team = Side.Demon, Ready = true });
                Assert.AreEqual(3, descriptions);
                guest.Team = Side.Angel;
                guest.Ready = false;
                Show(guest);
                Assert.AreEqual("未准备", seat.Status.text);
                Assert.AreSame(seat.IdleBadge, seat.StatusBadge.sprite);
                Assert.AreSame(seat.Dawn, seat.TeamBadge.sprite);
                Show(null);
                Assert.IsFalse(seat.StatusBadge.gameObject.activeInHierarchy);
                Assert.IsFalse(seat.LocalFrame.activeInHierarchy);
                Assert.IsTrue(seat.Empty.transform.Find("Vacancy").gameObject.activeInHierarchy);
                Show(guest);
                Assert.AreEqual(5, descriptions);
                Assert.IsFalse(seat.Empty.gameObject.activeSelf);
                Assert.IsTrue(seat.Occupied.activeSelf);
                Assert.IsFalse(seat.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget));
            }
            finally { Object.DestroyImmediate(seat.gameObject); }
        }

        [UnityTest]
        public IEnumerator EditableLobbyButtonsRoundTrip()
        {
            yield return OpenMenu();
            yield return WaitForPage("MainMenuState", "Practice");
            var lobby = GameObject.Find("OnlineLobby");
            Assert.IsNotNull(lobby);
            var roomUi = lobby.GetComponent<LobbyView>();
            foreach (var input in new[] { roomUi.Nickname, roomUi.Address })
            {
                Assert.IsTrue(input.image.raycastTarget);
                Assert.AreEqual("LobbyField", input.image.sprite.name);
            }
            Assert.AreEqual(3, roomUi.Maps.Length);
            Assert.AreEqual(4, roomUi.Seats.Length);
            ClickMenu("Practice");
            yield return WaitForPage("MainMenuState", "Loadout");
            Assert.IsTrue(view.Session.Practicing && view.Room.IsHost);
            Assert.AreEqual(2, roomUi.Seats.Count(s => s.gameObject.activeInHierarchy));
            Assert.IsTrue(roomUi.Seats[0].LocalFrame.activeInHierarchy);
            Assert.AreEqual("LobbyCrown", roomUi.Seats[0].StatusBadge.sprite.name);
            ClickMenu("Angel");
            yield return Until(() => view.Room.Me.Team == Side.Angel && view.Room.Game.Count() == 2, "陪练房间选边");
            ClickMenu("Tiles");
            yield return Until(() => view.Room.Game.Map == Arena.Tiles, "房主切图");
            ClickMenu("Loadout");
            yield return WaitForPage("MainMenuState", "Tab_Character");
            Assert.IsFalse(lobby.activeInHierarchy);
            Assert.AreEqual(1, Object.FindObjectsOfType<CanvasGroup>().Count(g => g.name == "DreamMenu"));
            var personal = GameObject.Find("PersonalMenu");
            var images = personal.GetComponentsInChildren<Image>(true);
            Assert.AreEqual("LobbyKit", images.Single(i => i.name == "LobbyEmblem").sprite.name);
            Assert.IsFalse(images.Single(i => i.name == "SeatTag").raycastTarget);
            var focus = images.Where(i => i.name == "Focus_Character" || i.name == "Focus_Weapon").ToArray();
            Assert.AreEqual(4, focus.Length);
            Assert.IsTrue(focus.All(i => i.sprite.name == "LobbyFocus" && !i.raycastTarget));
            Assert.AreEqual(1, focus.Count(i => i.isActiveAndEnabled));
            ClickMenu("Tab_Weapon");
            yield return Until(() => focus.Any(i => i.name == "Focus_Weapon" && i.isActiveAndEnabled), "武器页签焦点");
            ClickMenu("BackBtn");
            yield return WaitForPage("MainMenuState", "Leave");
            Assert.AreSame(lobby, GameObject.Find("OnlineLobby"));
            Assert.IsNull(GameObject.Find("PersonalMenu"));
            ClickMenu("Leave");
            yield return WaitForPage("MainMenuState", "Exit");
            Assert.IsNull(view.Room.Game);
            ClickMenu("Exit");
            yield return Until(() => view == null && GameObject.Find("StartGameBtn") != null, "退出联机大厅");
            Assert.IsNull(GameObject.Find("OnlineLobby"));
        }

        [UnityTest]
        public IEnumerator OriginalMenusPreserveChoicesAndReplay()
        {
            int previousScene = SceneManager.GetActiveScene().handle;
            controller.SetState(new MainMenuState(controller), "MainMenuState");
            yield return Until(() => SceneManager.GetActiveScene().handle != previousScene, "加载本次主菜单");
            yield return WaitForPage("MainMenuState", "Welcome");
            var menu = GameObject.Find("DreamMenu").GetComponent<CanvasGroup>();
            Assert.IsTrue(menu.interactable && menu.blocksRaycasts);
            Assert.AreEqual(SceneManager.GetActiveScene(), menu.gameObject.scene);
            CheckMenuBackdrop("PopSky");
            ClickMenu("StartGameBtn");
            yield return WaitForPage("SelectState", "Guide");
            CheckMenuBackdrop("PopSoda");
            ClickMenu("CharactorBtn");
            yield return WaitForPage("CharactorState", "PreviewName");
            CheckMenuBackdrop("PopOrbit");
            var stand = GameObject.Find("CloudStand").GetComponent<Image>();
            Assert.AreEqual("CloudStand", stand.sprite.name);
            Assert.IsFalse(stand.raycastTarget);
            Assert.AreEqual(0, stand.transform.GetSiblingIndex());
            var glow = stand.transform.parent.Find("StandGlow").GetComponent<Image>();
            Assert.IsTrue(glow.isActiveAndEnabled);
            Assert.IsFalse(glow.raycastTarget);
            Assert.AreEqual(1, glow.transform.GetSiblingIndex());
            Assert.AreEqual("StandGlow", glow.sprite.name);
            Assert.AreEqual("光", GameObject.Find("PreviewName").GetComponent<Text>().text);
            ClickMenu("NextBtn");
            yield return WaitForPage("SelectState", "Guide");
            ClickMenu("WeaponBtn");
            yield return WaitForPage("WeaponState", "PreviewName");
            string original = GameObject.Find("PreviewName").GetComponent<Text>().text;
            Assert.AreEqual(WeaponConfigDatabase.Get(2).description.Split('：')[0], original);
            yield return SelectCard("Option_Weapon_3", 1);
            string saved = GameObject.Find("PreviewName").GetComponent<Text>().text;
            Assert.AreNotEqual(original, saved);
            if (GameObject.Find("Tab_Pattern") != null) ClickMenu("Tab_Pattern");
            yield return SelectCard("Option_Pattern_3", 2);
            ClickMenu("NextBtn");
            yield return WaitForPage("SelectState", "Guide");
            ClickMenu("WeaponBtn");
            yield return WaitForPage("WeaponState", "PreviewName");
            Assert.AreEqual(saved, GameObject.Find("PreviewName").GetComponent<Text>().text);
            yield return SelectCard("Option_Weapon_4", 1);
            ClickMenu("BackBtn");
            yield return WaitForPage("SelectState", "Guide");
            Assert.AreEqual(saved, GameObject.Find("WeaponBtn").transform.Find("Value").GetComponent<Text>().text);
            ClickMenu("MapBtn");
            yield return WaitForPage("MapState", "PreviewName");
            yield return SelectCard("Option_Map_2", 2);
            Assert.AreEqual("黑白块", GameObject.Find("PreviewName").GetComponent<Text>().text);
            ClickMenu("NextBtn");
            yield return WaitForPage("SelectState", "Guide");
            ClickMenu("NextBtn");
            for (int pass = 0; pass < 2; pass++)
            {
                yield return Until(() => InBattle, "原菜单进入黑白块");
                var game = DreamDreamGame.Active;
                Assert.IsInstanceOf<BlackAndWhiteRuleHandler>(game.Rules);
                var selected = ((DataWeapon)game.LocalCharacter.GetWeapon()).GetConfig();
                Assert.AreEqual(3, selected.id);
                Assert.AreEqual(3, selected.bulletId);
                var assembled = ((DataWeapon)game.LocalCharacter.GetWeapon()).RuntimePattern;
                Assert.AreEqual(3, assembled.layers.Single().bulletId);
                Assert.AreEqual(HideFlags.HideAndDontSave, assembled.hideFlags);
                game.GameOver(pass == 0 ? -1 : 0);
                yield return WaitForPage("GameOverState", "ReplayBtn");
                Assert.AreEqual(pass == 0 ? "平局！" : "GAME OVER", GameObject.Find("GameOverText").GetComponent<Text>().text);
                Assert.AreEqual("黑白块", GameObject.Find("ResultMap").GetComponent<Text>().text);
                Assert.IsTrue(GameObject.Find("ResultLoadout").GetComponent<Text>().text.Contains(saved));
                Assert.AreEqual(96, Enumerable.Range(0, 2).Sum(i => int.Parse(GameObject.Find("Stat" + i + "Value").GetComponent<Text>().text)));
                var theme = pass == 0 ? "Draw" : "Loss";
                Assert.AreEqual("Result" + theme + "Ribbon", GameObject.Find("ResultRibbon").GetComponent<Image>().sprite.name);
                var medal = GameObject.Find("DreamMenu").transform.Find("Star").GetComponent<Image>();
                Assert.AreEqual("Result" + theme + "Star", medal.sprite.name);
                Assert.IsFalse(medal.raycastTarget);
                var paper = GameObject.Find("VictoryConfetti").GetComponent<Graphic>();
                Assert.IsFalse(paper.raycastTarget);
                Assert.IsFalse(paper.enabled);
                ClickMenu(pass == 0 ? "ReplayBtn" : "ReturnMainMenuBtn");
            }
            yield return WaitForPage("MainMenuState", "Welcome");
        }

        private IEnumerator SelectGale(bool confirm)
        {
            ClickMenu("CharactorBtn");
            yield return WaitForPage("CharactorState", "PreviewName");
            Assert.AreEqual("光", GameObject.Find("PreviewName").GetComponent<Text>().text);
            yield return SelectCard("Option_Character_2", 1);
            Assert.AreEqual("狂风恶魔", GameObject.Find("PreviewName").GetComponent<Text>().text);
            ClickMenu(confirm ? "NextBtn" : "BackBtn");
            yield return WaitForPage("SelectState", "Guide");
            var card = GameObject.Find("CharactorBtn");
            Assert.AreEqual(confirm ? "狂风恶魔" : "光", card.transform.Find("Value").GetComponent<Text>().text);
            var portrait = Resources.Load<Sprite>("UI/DreamMenu/Illustrations/Gale");
            Assert.IsNotNull(portrait);
            Assert.AreEqual(confirm, card.GetComponentsInChildren<Image>().Any(image => image.sprite == portrait));
        }

        private static void CheckGale(ICharacter character, bool local)
        {
            Assert.IsInstanceOf<DataCharacter>(character);
            Assert.AreEqual(SceneRules.GaleId, ((DataCharacter)character).GetConfig().id);
            Assert.AreEqual("Gale", character.GetName());
            Assert.AreEqual((int)Side.Demon, character.GetRace());
            Assert.AreEqual(local, character.IsLocalPlayer);
            Assert.AreEqual(local, character.GetComponent<PlayerInput>().enabled);
            var animator = character.transform.Find("CharacterAnimator").GetComponent<Animator>();
            Assert.IsTrue(animator.isHuman && animator.avatar.isValid && !animator.applyRootMotion);
            Assert.AreEqual("Gale", animator.runtimeAnimatorController.name);
            CollectionAssert.AreEquivalent(new[] { "idle", "walk", "attack", "die" }, animator.runtimeAnimatorController.animationClips.Select(c => c.name));
            var skins = animator.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(33, skins.Length);
            var materials = skins.SelectMany(s => s.sharedMaterials).ToArray();
            Assert.AreEqual(47, materials.Length);
            var accents = new[] { "GA_02_Face", "GA_Ear", "GA_Brass", "GA_Jade" };
            foreach (var material in materials)
            {
                Assert.IsNotNull(material);
                if (accents.Contains(material.name))
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name, material.name);
                    Assert.IsNotNull(material.GetTexture("_BaseMap"), material.name);
                }
                else CheckToyMaterial(material);
            }
            Assert.AreEqual(28, materials.Count(m => m.shader.name == "MyShader/DreamToy"));
            CollectionAssert.AreEquivalent(new[] { "GaleBody", "GaleHair", "GaleWoven", "GaleHide", "GaleFang" },
                materials.Where(m => m.shader.name == "MyShader/DreamToy").Select(m => m.name).Distinct());
        }

        private static void CheckToyMaterial(Material material)
        {
            Assert.IsNotNull(material);
            Assert.AreEqual("MyShader/DreamToy", material.shader.name, material.name);
            Assert.IsTrue(material.shader.isSupported, material.name);
            Assert.IsNotNull(material.GetTexture("_BaseMap"), material.name);
            Assert.IsTrue(material.HasColor("_BaseColor"), material.name);
            Assert.AreEqual(0f, material.GetFloat("_PigmentMix"), material.name);
            Assert.AreEqual(1f, material.GetFloat("_CharacterRim"), material.name);
            Assert.Greater(material.GetFloat("_RimStrength"), 0f, material.name);
        }

        [Test]
        public void LightKeepsFaceShaderAndUsesToyMaterials()
        {
            var prefab = Resources.Load<GameObject>("Prefab/Character/Light");
            Assert.IsNotNull(prefab);
            var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(6, skins.Length);
            foreach (var skin in skins)
            {
                var materials = skin.sharedMaterials;
                Assert.AreEqual(skin.name == "body" ? 2 : 1, materials.Length, skin.name);
                CheckToyMaterial(materials[0]);
                Assert.AreEqual(skin.name.StartsWith("hair_") ? "LightHair" : "LightBody", materials[0].name, skin.name);
            }
            var face = skins.Single(s => s.name == "body").sharedMaterials[1];
            Assert.AreEqual("Unlit/face", face.shader.name);
            Assert.IsNotNull(face.GetTexture("_ShadowMap"));
        }

        [UnityTest]
        public IEnumerator SoloSidesUseOriginalPlayersAndAI()
        {
            int previousScene = SceneManager.GetActiveScene().handle;
            controller.SetState(new MainMenuState(controller), "MainMenuState");
            yield return Until(() => SceneManager.GetActiveScene().handle != previousScene, "加载主菜单");
            yield return WaitForPage("MainMenuState", "Welcome");
            foreach (int side in new[] { 1, 2 })
            {
                ClickMenu("StartGameBtn");
                yield return WaitForPage("SelectState", "Guide");
                string choice = side == 1 ? "SoloAngel" : "SoloDemon";
                ClickMenu(choice);
                if (side == (int)Side.Demon)
                {
                    yield return SelectGale(false);
                    yield return SelectGale(true);
                    ClickMenu("SoloAngel");
                    Assert.AreEqual("光", GameObject.Find("CharactorBtn").transform.Find("Value").GetComponent<Text>().text);
                    ClickMenu("CharactorBtn");
                    yield return WaitForPage("CharactorState", "PreviewName");
                    Assert.IsNull(GameObject.Find("Option_Character_2"));
                    Assert.IsNull(GameObject.Find("NextOption"));
                    Assert.AreEqual("光", GameObject.Find("PreviewName").GetComponent<Text>().text);
                    ClickMenu("BackBtn");
                    yield return WaitForPage("SelectState", "Guide");
                    ClickMenu(choice);
                    yield return SelectGale(true);
                }
                ClickMenu("MapBtn");
                yield return WaitForPage("MapState", "PreviewName");
                yield return SelectCard("Option_Map_2", 2);
                Assert.IsFalse(GameObject.Find("DifficultyMid").GetComponent<Button>().interactable);
                var difficulty = side == 1 ? MapDifficulty.Easy : MapDifficulty.Hard;
                string difficultyButton = "Difficulty" + difficulty;
                ClickMenu(difficultyButton);
                ClickMenu("NextBtn");
                yield return WaitForPage("SelectState", "Guide");
                ClickMenu("MapBtn");
                yield return WaitForPage("MapState", "PreviewName");
                Assert.IsFalse(GameObject.Find(difficultyButton).GetComponent<Button>().interactable);
                ClickMenu("DifficultyMid");
                ClickMenu("BackBtn");
                yield return WaitForPage("SelectState", "Guide");
                Assert.IsTrue(GameObject.Find(choice).transform.Find("Selected").gameObject.activeSelf);
                ClickMenu("NextBtn");
                for (int round = 0; round < 2; round++)
                {
                    yield return Until(() => InBattle, "单人对战和本地跟随镜头");
                    var game = DreamDreamGame.Active;
                    Assert.IsNull(game.Online);
                    foreach (var button in new[] { "hard", "mid", "easy", difficultyButton })
                        Assert.IsNull(GameObject.Find(button), button);
                    const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    var solo = typeof(DreamDreamGame).GetProperty("Solo", flags).GetValue(game);
                    Assert.AreEqual(difficulty, solo.GetType().GetProperty("Difficulty", flags).GetValue(solo));
                    var players = game.GetCharacters();
                    Assert.AreEqual(2, players.Count);
                    Assert.AreSame(game.LocalCharacter, players.Single(p => p.IsLocalPlayer));
                    Assert.AreEqual(side, game.LocalCharacter.GetRace());
                    var rival = players.Single(p => !p.IsLocalPlayer);
                    Assert.AreEqual(3 - side, rival.GetRace());
                    var demon = players.Single(p => p.GetRace() == (int)Side.Demon);
                    CheckGale(demon, side == (int)Side.Demon);
                    Assert.IsFalse(players.Single(p => p.GetRace() == (int)Side.Angel) is DataCharacter);
                    var tiles = (BlackAndWhiteRuleHandler)game.Rules;
                    Assert.GreaterOrEqual(tiles.CellAt(rival.SpawnPoint), 0);
                    Assert.GreaterOrEqual(tiles.CellAt(game.LocalCharacter.SpawnPoint), 0);
                    Assert.AreNotEqual(rival.SpawnPoint, game.LocalCharacter.SpawnPoint);
                    Assert.IsNotNull(GameObject.Find("SoloName"));
                    yield return Until(() => (rival.transform.position - rival.SpawnPoint).sqrMagnitude > 1f &&
                        Enumerable.Range(0, 96).Any(i => tiles.OwnerAt(i) != 1 + (i / 12 + i % 12) % 2), "电脑移动并翻面", 8f);
                    game.GameOver(-1);
                    yield return WaitForPage("GameOverState", "ReplayBtn");
                    Assert.IsNull(DreamDreamGame.Active);
                    Assert.IsTrue(GameObject.Find("ResultLoadout").GetComponent<Text>().text.Contains(side == (int)Side.Demon ? "狂风恶魔" : "光"));
                    ClickMenu(round == 0 ? "ReplayBtn" : "ReturnMainMenuBtn");
                }
                yield return WaitForPage("MainMenuState", "Welcome");
            }
        }

        private IEnumerator OpenMenu()
        {
            int previousScene = SceneManager.GetActiveScene().handle;
            controller.SetState(new MainMenuState(controller), "MainMenuState");
            yield return Until(() => SceneManager.GetActiveScene().handle != previousScene &&
                GameObject.Find("SettingBtn") != null, "主菜单加载");
            controller.StateUpdate();
            var button = GameObject.Find("SettingBtn").GetComponent<Button>();
            Assert.IsTrue(button.IsInteractable());
            yield return null;
            ClickMenu("SettingBtn");
            yield return Until(() => Object.FindObjectOfType<OnlineView>() != null, "ONLINE 入口");
            view = Object.FindObjectOfType<OnlineView>();
            Assert.IsTrue(view.InLobby && view.Room.SceneBattle && Application.runInBackground);
            Assert.IsFalse(button.gameObject.activeInHierarchy);
            Assert.AreEqual(1, Object.FindObjectsOfType<OnlineView>().Length);
            Assert.IsNull(view.GetComponentInChildren<Camera>(true));
        }

        private static bool InBattle => SceneManager.GetActiveScene().name == "BattleState" &&
            DreamDreamGame.Active?.LocalCharacter != null && Camera.main != null &&
            Camera.main.GetComponent<ArenaCameraFollow>()?.Target == DreamDreamGame.Active.LocalCharacter.transform;

        private void CheckPlayers(int localId, int count)
        {
            var game = DreamDreamGame.Active;
            Assert.IsTrue(game.Initialized && game.Online.Playing);
            Assert.AreEqual(count, game.GetCharacters().Count);
            Assert.AreSame(game.Player(localId), game.LocalCharacter);
            Assert.AreEqual(1, game.GetCharacters().Count(c => c.IsLocalPlayer));
            Assert.AreEqual(count, game.GetCharacters().Select(c => c.SpawnPoint).Distinct().Count());
            var markers = game.GetInitCharacterPosition();
            Assert.AreEqual(count, markers.Length);
            for (int i = 0; i < count; i++)
            {
                var seat = game.Online.Players[i];
                SceneRules.Spawn(game.Online.Map, game.Online.Players, i, out float x, out float z);
                Assert.Less(Vector3.Distance(new Vector3(x, 0, z), markers[i]), 0.01f, $"P{seat.Id} 出生标记");
                Assert.Less(Vector3.Distance(markers[i], game.Player(seat.Id).SpawnPoint), 0.01f, $"P{seat.Id} 出生位置");
            }
            Assert.AreEqual(1, Object.FindObjectsOfType<ArenaCameraFollow>().Length);
            Assert.AreSame(game.LocalCharacter.transform, Camera.main.GetComponent<ArenaCameraFollow>().Target);
            Assert.IsFalse(Camera.main.transform.IsChildOf(view.transform));
            Assert.IsNotNull(GameObject.Find("CurrentHP").GetComponent<Slider>());
            Assert.AreEqual(SceneRules.Mission(game.Online.Map, view.Room.Me.Team),
                GameObject.Find("missionIntroduceUI").GetComponent<Text>().text);
            foreach (var actor in game.GetCharacters())
            {
                Assert.AreEqual((int)view.Room.Game.Get(actor.PlayerId).Team, actor.GetRace());
                Assert.AreEqual(actor.GetRace(), actor.GetBelong());
                Assert.AreEqual(actor.PlayerId == localId, actor.GetComponent<PlayerInput>().enabled);
                Assert.IsNotNull(actor.GetComponent<PlayerInputHandler>());
                Assert.IsNotNull(actor.GetComponentInChildren<Animator>());
                Assert.IsNotNull(actor.GetWeapon());
                Assert.IsTrue(actor.GetComponentsInChildren<Renderer>().Any(r =>
                    (Camera.main.cullingMask & (1 << r.gameObject.layer)) != 0));
            }
        }

        private static bool ShowingResult(int winner)
        {
            if (SceneManager.GetActiveScene().name != "GameOverState" || GameObject.Find("ReturnMainMenuBtn") == null) return false;
            string expected = winner == 0 ? "平局！" : winner == 1 ? "梦天使胜利！" : "梦恶魔胜利！";
            if (GameObject.Find("GameOverText")?.GetComponent<Text>()?.text != expected) return false;
            var label = GameObject.Find("ReturnMainMenuBtn").GetComponentInChildren<Text>();
            return label != null && label.isActiveAndEnabled && label.font != null && !label.raycastTarget &&
                (label.text == "返回房间" || label.text == "BACK TO ROOM");
        }

        private IEnumerator StartHostRound(Room guest, Arena map)
        {
            var room = view.Room;
            room.Pick(map);
            yield return Until(() => guest.Game?.State == Phase.Lobby && guest.Game.Map == map, "同步选图");
            guest.Choose(Side.Angel);
            guest.SetReady(true);
            yield return Until(() => room.Game.StartBlock == "", "客人选边和准备");
            Assert.IsTrue(room.Start());
            yield return Until(() => InBattle && guest.Game.State == Phase.Countdown, "进入原场地并等待其他人");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(view.InLobby);
            Assert.AreEqual(Phase.Countdown, room.Game.State);
            if (map == Arena.Tiles)
            {
                var tiles = (BlackAndWhiteRuleHandler)DreamDreamGame.Active.Rules;
                Assert.AreEqual(90f, tiles.Remaining);
                Assert.AreEqual(48, tiles.White);
                Assert.AreEqual(48, tiles.Black);
                Assert.IsTrue(Enumerable.Range(0, 96).All(i => tiles.OwnerAt(i) == 1 + (i % 12 + i / 12) % 2));
                var grid = GameObject.Find("lattices").transform;
                var board = grid.parent.Find("PorcelainBoard");
                Assert.IsNotNull(board);
                Assert.IsFalse(grid.parent.Find("Moonlight").gameObject.activeSelf);
                Assert.IsEmpty(board.GetComponentsInChildren<Collider>());
                var tileSurface = board.Find("Tile_0").GetComponent<Renderer>();
                var lights = new MaterialPropertyBlock();
                tileSurface.GetPropertyBlock(lights);
                var roomLights = grid.parent.GetComponentsInChildren<Light>();
                Assert.AreEqual(1, roomLights.Length);
                Assert.AreEqual(LightType.Directional, roomLights[0].type);
                Assert.IsTrue(roomLights[0].isActiveAndEnabled);
                Assert.AreEqual(0f, tileSurface.sharedMaterial.GetFloat("_IsWall"));
                var fixtures = grid.parent.Find("LightPanels");
                Assert.IsNotNull(fixtures);
                Assert.IsEmpty(fixtures.GetComponentsInChildren<Light>(true));
                Assert.IsEmpty(fixtures.GetComponentsInChildren<Collider>(true));
                var cards = fixtures.GetComponentsInChildren<MeshRenderer>()
                    .Where(card => card.enabled && card.sharedMaterial != null &&
                                   card.sharedMaterial.shader.name == "MyShader/LightPanel" &&
                                   Mathf.Abs(card.transform.lossyScale.x * card.transform.lossyScale.y) >= .0001f &&
                                   card.sharedMaterial.GetFloat("_Intensity") > 0f).Take(8).ToArray();
                Assert.AreEqual((float)cards.Length, lights.GetFloat("_PanelCount"));
                var poses = lights.GetVectorArray("_PanelPoses");
                var axes = lights.GetVectorArray("_PanelAxes");
                var tints = lights.GetVectorArray("_PanelTints");
                for (int i = 0; i < cards.Length; i++)
                {
                    var panel = cards[i].transform;
                    var lamp = cards[i].sharedMaterial;
                    Assert.IsTrue(lamp.shader.isSupported);
                    Assert.Greater(Vector3.Dot(panel.forward, Vector3.up), .999f);
                    Assert.Less(Vector3.Distance((Vector3)poses[i], panel.position), .001f);
                    Assert.AreEqual(lamp.GetFloat("_Intensity"), poses[i].w, .001f);
                    Vector4 tint = lamp.GetColor("_BaseColor").linear;
                    tint.w = lamp.GetFloat("_Softness");
                    Assert.Less(Vector4.Distance(tint, tints[i]), .001f);
                    Assert.AreEqual(panel.right.x, axes[i].x, .001f);
                    Assert.AreEqual(panel.right.z, axes[i].y, .001f);
                    Assert.AreEqual(Mathf.Abs(panel.lossyScale.x) * .5f, axes[i].z, .001f);
                    Assert.AreEqual(Mathf.Abs(panel.lossyScale.y) * .5f, axes[i].w, .001f);
                }
                var back = board.Find("Back").GetComponent<Renderer>();
                Assert.AreEqual("WallWhite", back.sharedMaterial.name);
                Assert.AreEqual(1f, back.sharedMaterial.GetFloat("_IsWall"));
                var glaze = new MaterialPropertyBlock();
                back.GetPropertyBlock(glaze);
                Assert.AreEqual((float)cards.Length, glaze.GetFloat("_PanelCount"));
                CollectionAssert.AreEqual(poses, glaze.GetVectorArray("_PanelPoses"));
                CollectionAssert.AreEqual(axes, glaze.GetVectorArray("_PanelAxes"));
                CollectionAssert.AreEqual(tints, glaze.GetVectorArray("_PanelTints"));
                var reflected = glaze.GetTexture("_ReflectedTiles");
                Assert.IsNotNull(reflected);
                Assert.AreEqual(12, reflected.width);
                Assert.AreEqual(8, reflected.height);
                foreach (var key in new[] { "Back", "Left", "Right", "Front", "Tile_0", "Tile_1" })
                {
                    var surface = board.Find(key).GetComponent<Renderer>();
                    var material = surface.sharedMaterial;
                    Assert.AreEqual("MyShader/PorcelainGlaze", material.shader.name);
                    Assert.IsTrue(material.shader.isSupported);
                    Assert.GreaterOrEqual(material.FindPass("ActorMirror"), 0);
                    Assert.That(material.GetFloat("_ReflectionStrength"), Is.InRange(.1f, .3f));
                    surface.GetPropertyBlock(glaze);
                    Assert.AreSame(reflected, glaze.GetTexture("_ReflectedTiles"));
                    Assert.IsInstanceOf<RenderTexture>(glaze.GetTexture("_ReflectedActors"));
                }
                for (int i = 0; i < 96; i++)
                {
                    var tile = board.Find("Tile_" + i);
                    Assert.AreEqual(tiles.OwnerAt(i) == 1 ? "TileWhite" : "TileBlack", tile.GetComponent<Renderer>().sharedMaterial.name);
                    Assert.IsFalse(grid.GetChild(i).GetComponent<Renderer>().enabled);
                    Assert.IsTrue(grid.GetChild(i).GetComponent<Collider>().enabled);
                }
                Assert.AreEqual(1, Object.FindObjectsOfType<PatternDreamer>().Length);
                Assert.IsEmpty(Object.FindObjectsOfType<PatternAreaView>());
                Assert.IsEmpty(DreamDreamGame.Active.ActiveBullets);
            }
            guest.SceneLoaded(guest.Game.Round);
            yield return Until(() => guest.Game.State == Phase.Playing && guest.SceneFrame != null, "首帧场景同步");
            Assert.AreEqual(1f, Time.timeScale);
            CheckPlayers(1, 2);
            Assert.IsFalse(DreamDreamGame.Active.IsReplica);
            Assert.AreEqual(2, DreamDreamGame.Active.LocalCharacter.GetRace());
        }

        private IEnumerator CheckTileGame(Room guest)
        {
            var game = DreamDreamGame.Active;
            var tiles = game.Rules as BlackAndWhiteRuleHandler;
            Assert.IsNotNull(tiles);
            Object.FindObjectOfType<PatternDreamer>().director.enabled = false;
            Assert.AreEqual(96, GameObject.Find("lattices").transform.childCount);
            var demon = game.Player(1);
            var angel = game.Player(2);
            var origin = angel.transform.position;
            var input = new BattleInput { X = 1, HasAim = true, AimX = 8, AimZ = 1, FireTap = true, FireHeld = true };
            guest.Submit(input);
            input.FireTap = false;
            yield return Until(() =>
            {
                if (game.ActiveBullets.Keys.Any(b => b != null && b.GetBelong() == angel.GetRace())) return true;
                guest.Submit(input);
                return false;
            }, "客机输入生成原弹幕", 5f);
            yield return Until(() => angel.transform.position.x > origin.x + 0.02f, "移动对应的远端角色");
            guest.Submit(default);
            yield return Until(() => (angel.transform.position - origin).sqrMagnitude > 0, "原角色移动");
            var localHp = game.GetHP();
            angel.SetHP(-200);
            Assert.IsTrue(angel.IsDead);
            Assert.AreEqual(localHp, game.GetHP());
            Assert.AreEqual(1f, GameObject.Find("CurrentHP").GetComponent<Slider>().value, 0.001f);
            yield return Until(() => !angel.IsDead && angel.GetHP() > 0, "倒地后回到原出生点");
            Assert.AreEqual(Phase.Playing, view.Room.Game.State);
            Assert.Less((angel.transform.position - angel.SpawnPoint).sqrMagnitude, 0.1f);

            Vector3 point = new Vector3(-1, 0, 1);
            int index = tiles.CellAt(point);
            Assert.GreaterOrEqual(index, 0);
            var model = GameObject.Find("PorcelainBoard").transform.Find("Tile_" + index);
            var face = model.GetComponent<Renderer>();
            float rest = model.localPosition.y;
            Assert.AreEqual(1, tiles.OwnerAt(index));
            demon.transform.position = point;
            yield return Until(() => model.localPosition.y < rest - .059f, "踩住只下沉");
            Assert.AreEqual(1, tiles.OwnerAt(index));
            Assert.AreEqual("TileWhite", face.sharedMaterial.name);
            demon.transform.position = demon.SpawnPoint;
            yield return Until(() => tiles.OwnerAt(index) == 2, "恶魔离格后翻黑");
            yield return Until(() => face.sharedMaterial.name == "TileBlack" && Mathf.Approximately(model.localPosition.y, rest), "黑瓷砖回落");
            demon.transform.position = point;
            angel.transform.position = point;
            yield return Until(() => model.localPosition.y < rest - .059f, "两人同格");
            demon.transform.position = demon.SpawnPoint;
            controller.StateUpdate();
            Assert.AreEqual(2, tiles.OwnerAt(index), "仍有天使站立，保持黑色");
            guest.Submit(new BattleInput { MapTap = true });
            yield return Until(() => tiles.OwnerAt(index - 1) == 1 && tiles.OwnerAt(index + 1) == 1 &&
                tiles.OwnerAt(index - 12) == 1 && tiles.OwnerAt(index + 12) == 1, "天使十字技能");
            Assert.AreEqual(2, tiles.OwnerAt(index), "技能跳过站立格");
            angel.transform.position = angel.SpawnPoint;
            yield return Until(() => tiles.OwnerAt(index) == 1, "梦天使最后离开才翻白");
            Assert.Greater(tiles.White, tiles.Black);
            typeof(BlackAndWhiteRuleHandler).GetProperty(nameof(tiles.Remaining)).SetValue(tiles, 0.001f);
            yield return Until(() => tiles.Remaining == 0f, "最后一帧由原地图倒计时结算");
        }

        private IEnumerator CheckDominoGame(Room guest)
        {
            var domino = DreamDreamGame.Active.Rules as DominoRuleHandler;
            Assert.IsNotNull(domino);
            Assert.IsFalse(domino.enableRival);
            Assert.IsTrue(domino.demonWinOnTimeout);
            Assert.IsNotNull(domino.FinalPiece);
            Assert.IsTrue(domino.FinalPiece.IsFinal);
            var surface = Resources.Load<Material>("Prefab/Map/WhiteBoxSurface");
            Assert.IsNotNull(surface);
            Assert.AreEqual("Universal Render Pipeline/Lit", surface.shader.name);
            Assert.AreSame(surface, domino.FinalPiece.GetComponentInChildren<Renderer>().sharedMaterial);
            foreach (string part in new[] { "StartPedestal", "FinalPedestal", "DreamerBody", "DreamerHead", "DreamerHand" })
            {
                var visual = GameObject.Find(part);
                Assert.IsNotNull(visual, part);
                var renderer = visual.GetComponent<Renderer>();
                Assert.AreSame(surface, renderer.sharedMaterial, part);
                Assert.IsTrue(renderer.HasPropertyBlock(), part);
            }
            Assert.AreEqual(3, domino.Dreamer.Routes.Count);
            Assert.IsTrue(DreamDreamGame.Active.GetCharacters().All(c =>
                c.GetComponent<DominoPlayerBody>() != null && c.GetComponent<DominoSkillController>() != null));
            yield return Until(() => domino.StandingPieces.Any(p => !p.IsFinal && !p.IsGolden), "原做梦人沿配置路线铺牌");
            guest.Submit(new BattleInput { MapTap = true, HasAim = true, AimX = 14, AimZ = -10 });
            yield return Until(() => domino.GoldenAlive == 1, "客机放置原黄金牌");
            var frame = new BattleFrame();
            yield return Until(() =>
            {
                frame.Decode(guest.SceneFrame, guest.Game);
                return frame.Pieces.Any(p => p.Final) && frame.Pieces.Any(p => p.Color == (byte)DominoColor.Gold);
            }, "原牌体和路线同步");
            Assert.Greater(frame.Actors.Single(p => p.Id == 2).Cooldown, 0);
            Assert.AreEqual(0, frame.Actors.Single(p => p.Id == 1).Cooldown);
            domino.SetRemainTime(0);
        }

        private IEnumerator CheckSwarmGame()
        {
            var game = DreamDreamGame.Active;
            var swarm = game.Rules as CockroachesSeaRuleHandler;
            Assert.IsNotNull(swarm);
            Assert.IsNotNull(game.GetDreamer());
            Assert.AreEqual(1, Object.FindObjectsOfType<Transform>().Count(t => t.name == "CockroachesPosition"));
            yield return Until(() => swarm.CurrentNum > 0, "原场景刷新蟑螂");
            var bug = swarm.Live[0];
            Assert.IsTrue(bug.GetComponent<CockroachAI>().enabled);
            int before = swarm.CurrentNum;
            int natural = swarm.SpawnedTotal;
            var spawn = bug.transform.position + Vector3.up;
            var dark = game.CreateBullet(1, spawn, Quaternion.identity, 2);
            Assert.IsNotNull(dark);
            var collider = dark.GetComponent<Collider>();
            Assert.IsNotNull(collider);
            bug.SendMessage("OnTriggerEnter", collider);
            bug.SendMessage("OnTriggerEnter", collider);
            Assert.AreEqual(before + 1, swarm.CurrentNum, "同一接触不能重复分裂");
            Assert.AreEqual(natural, swarm.SpawnedTotal);
            var light = game.CreateBullet(1, spawn, Quaternion.identity, 1);
            bug.SendMessage("OnTriggerEnter", light.GetComponent<Collider>());
            Assert.AreEqual(before, swarm.CurrentNum, "天使命中消灭一只");
            swarm.totalSpawnLimit = natural;
            swarm.winSustainTime = 0.2f;
            foreach (var remaining in swarm.Live.ToArray())
            {
                var shot = game.CreateBullet(1, spawn, Quaternion.identity, 1);
                remaining.SendMessage("OnTriggerEnter", shot.GetComponent<Collider>());
            }
            Assert.AreEqual(0, swarm.CurrentNum);
            Assert.AreEqual(Phase.Playing, game.Online.Session.Room.Game.State);
        }

        [UnityTest]
        public IEnumerator PersonalMenuCommitsAndClosesWithRoom()
        {
            yield return OpenMenu();
            var host = view.Room;
            Assert.IsTrue(host.Host("选择测试", 0, true));
            host.Choose(Side.Demon);
            var guest = Peer();
            Assert.IsTrue(guest.Join("另一位玩家", "127.0.0.1", host.Port));
            yield return Until(() => guest.Me != null, "加入个人配置房间");
            view.OpenLoadout();
            yield return WaitForPage("MainMenuState", "Tab_Weapon");
            Assert.IsFalse(GameObject.Find("SettingBtn"));
            Assert.AreEqual(1, Object.FindObjectsOfType<UnityEngine.EventSystems.EventSystem>().Length);
            ClickMenu("Tab_Weapon");
            yield return SelectCard("Option_Weapon_1", 3);
            ClickMenu("BackBtn");
            yield return null;
            Assert.IsNull(GameObject.Find("PersonalMenu"));
            Assert.AreEqual(2, host.Me.WeaponId);
            view.OpenLoadout();
            yield return WaitForPage("MainMenuState", "Tab_Character");
            ClickMenu("Tab_Weapon");
            yield return SelectCard("Option_Weapon_3", 1);
            ClickMenu("Tab_Character");
            yield return SelectCard("Option_Character_2", 1);
            Assert.AreEqual("狂风恶魔", GameObject.Find("PreviewName").GetComponent<Text>().text);
            ClickMenu("NextBtn");
            yield return Until(() => guest.Game.Get(1).WeaponId == 3 && guest.Game.Get(1).CharacterId == SceneRules.GaleId, "房主选择同步");
            Assert.IsTrue(guest.SelectLoadout(1, 4));
            yield return Until(() => !guest.SelectionPending && host.Game.Get(2).WeaponId == 4, "客机选择同步");
            Assert.AreEqual(3, host.Me.WeaponId);
            view.OpenLoadout();
            yield return WaitForPage("MainMenuState", "Tab_Weapon");
            ClickMenu("Tab_Weapon");
            yield return SelectCard("Option_Weapon_4", 1);
            yield return StartHostRound(guest, Arena.Tiles);
            Assert.IsNull(GameObject.Find("PersonalMenu"));
            var game = DreamDreamGame.Active;
            CheckGale(game.Player(1), true);
            Assert.AreEqual(3, ((DataWeapon)game.Player(1).GetWeapon()).GetConfig().id);
            Assert.AreEqual(4, ((DataWeapon)game.Player(2).GetWeapon()).GetConfig().id);
            game.GameOver(2);
            yield return Until(() => ShowingResult(2), "个人配置结算");
            yield return WaitForPage("GameOverState", "ResultLoadout");
            Assert.IsTrue(GameObject.Find("ResultLoadout").GetComponent<Text>().text.Contains(WeaponConfigDatabase.Get(3).description.Split('：')[0]));
            StringAssert.Contains("狂风恶魔", GameObject.Find("ResultLoadout").GetComponent<Text>().text);
            ClickMenu("ReturnMainMenuBtn");
            yield return Until(() => view.InLobby && guest.Game.State == Phase.Lobby, "回房保留配置");
            Assert.AreEqual(SceneRules.GaleId, host.Me.CharacterId);
            Assert.AreEqual(3, host.Me.WeaponId);
            Assert.AreEqual(4, guest.Me.WeaponId);
            host.Choose(Side.Angel);
            yield return Until(() => guest.Game.Get(1).Team == Side.Angel && guest.Game.Get(1).CharacterId == SceneRules.LightId, "换回天使后恢复光");
            Assert.AreEqual(3, host.Me.WeaponId);
            view.OpenLoadout();
            yield return WaitForPage("MainMenuState", "Tab_Weapon");
            Assert.IsNull(GameObject.Find("Option_Character_2"));
            Assert.AreEqual("光", GameObject.Find("PreviewName").GetComponent<Text>().text);
            view.Session.Leave();
            yield return Until(() => GameObject.Find("PersonalMenu") == null, "离房清理个人选单");
            Assert.IsNull(host.Game);
        }

        [UnityTest]
        public IEnumerator MenuHostThreeOriginalMapsAndReturn()
        {
            yield return OpenMenu();
            Room host = view.Room;
            Assert.IsTrue(host.Host("原场景房主", 0, true));
            host.Choose(Side.Demon);
            Room guest = Peer();
            Assert.IsTrue(guest.Join("客人", "127.0.0.1", host.Port));
            foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
            {
                var original = MapConfigDatabase.Get(SceneRules.MapName(map)).arena;
                int originalCount = original.playerNum;
                yield return StartHostRound(guest, map);
                Assert.AreEqual(originalCount, original.playerNum);
                if (map == Arena.Tiles) yield return CheckHostCamera();
                if (map == Arena.Tiles) yield return CheckTileGame(guest);
                if (map == Arena.Domino) yield return CheckDominoGame(guest);
                if (map == Arena.Swarm) yield return CheckSwarmGame();
                int winner = map == Arena.Domino ? 2 : 1;
                yield return Until(() => guest.Game?.State == Phase.Result && ShowingResult(winner), "原结算场景");
                Assert.AreEqual((Side)winner, guest.Game.Winner);
                Assert.IsNull(DreamDreamGame.Active);
                Assert.IsNotNull(guest.SceneFrame);
                if (map == Arena.Domino)
                {
                    Assert.AreEqual("未连通", GameObject.Find("Stat1Value").GetComponent<Text>().text);
                    Assert.AreEqual("直立", GameObject.Find("Stat2Value").GetComponent<Text>().text);
                }
                GameObject.Find("ReturnMainMenuBtn").GetComponent<Button>().onClick.Invoke();
                yield return Until(() => view.InLobby && guest.Game.State == Phase.Lobby, "原房间换图重开");
                Assert.AreSame(host, view.Room);
                Assert.IsFalse(guest.Me.Ready);
                Assert.AreEqual(2, host.Game.Count());
            }
            view.Session.Leave();
            var screen = (DuelScreen)typeof(OnlineView).GetField("screen", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);
            screen.Escape();
            yield return Until(() => view == null && GameObject.Find("StartGameBtn") != null, "返回单机主菜单");
            Assert.AreEqual(originalBackground, Application.runInBackground);
            var info = new Dictionary<string, string>
            {
                { "mapname", "BlackAndWhite" }, { "charactername", "Light" },
                { "weaponname", "ShotGun3" }, { "bulletname", "NormalBullet" }
            };
            controller.SetState(new BattleState(controller, info), "BattleState");
            yield return Until(() => InBattle, "联机退出后的单机战斗");
            var single = DreamDreamGame.Active;
            Assert.IsNull(single.Online);
            Assert.AreEqual(1, single.GetCharacters().Count);
            Assert.AreSame(single.GetCharacters()[0], single.LocalCharacter);
            var singleTiles = (BlackAndWhiteRuleHandler)single.Rules;
            Assert.Greater(singleTiles.Remaining, 0f);
            single.LocalCharacter.SetHP(-200);
            yield return Until(() => SceneManager.GetActiveScene().name == "GameOverState" &&
                GameObject.Find("GameOverText")?.GetComponent<Text>()?.text == "GAME OVER" &&
                DreamDreamGame.Active == null, "单机提前倒地应显示失败，不是黑白块到时平局");
        }

        private static ScenePose Pose(float x, float z, float y = 0) => new ScenePose { X = x, Y = y, Z = z, Qw = 1 };

        private static BattleFrame RemoteFrame(Room host)
        {
            var frame = new BattleFrame { Round = host.Game.Round, Map = host.Game.Map, Remaining = 45, San = 65 };
            foreach (var p in host.Game.Players)
            {
                if (p == null) continue;
                frame.Actors.Add(new BattleFrame.Actor { Id = p.Id, Hp = 100 - p.Id, Pose = Pose(-10 + 4 * p.Id, 1) });
            }
            frame.Bullets.Add(new BattleFrame.Visual { Id = 51, Model = 1, Team = 2, Pose = Pose(-2, 3, 1) });
            if (frame.Map == Arena.Tiles)
            {
                for (int i = 0; i < frame.Owners.Length; i++)
                    frame.Owners[i] = (byte)(1 + (i / 12 + i % 12) % 2);
                frame.Owners[0] = 2;
                frame.Owners[1] = 1;
                var library = Resources.Load<PatternEffects>(PatternEffects.ResourcePath);
                var layer = Resources.Load<BulletPatternData>("BulletPatterns/Moonfall").layers[0];
                frame.PatternTime = 4.05f;
                frame.SkillId = 3;
                frame.SkillTime = .35f;
                frame.Areas.Add(new BattleFrame.Area
                {
                    Id = 12, X = 6, Z = 1, Radius = 1.8f, Duration = 1.6f, Remaining = 0.7f,
                    WarningEffect = library.IdOf(layer.warningEffect), ImpactEffect = library.IdOf(layer.impactEffect)
                });
                frame.Bullets.Add(new BattleFrame.Visual { Id = 52, Model = 20, Team = 0, Pose = Pose(0, 3, 0.5f) });
            }
            else if (frame.Map == Arena.Domino)
            {
                frame.Hand = Pose(1, -4, 6);
                frame.RouteCount = 3;
                frame.Pieces.Add(new BattleFrame.Piece { Id = 1, Weight = 4, Final = true, Pose = Pose(0, 16) });
                frame.Pieces.Add(new BattleFrame.Piece { Id = 2, Weight = 1, State = (byte)DominoState.Fallen, Pose = Pose(3, 0) });
            }
            else
            {
                frame.HasDreamer = true;
                frame.Dreamer = Pose(0, 3, 3);
                frame.StartTime = frame.StopTime = -1;
                frame.Bugs.Add(new BattleFrame.Visual { Id = 1, Pose = Pose(-1, 3) });
                frame.Lines.Add(new BattleFrame.Visual { Id = 1, Pose = Pose(0, 1), Time = 0.25f });
            }
            return frame;
        }

        [UnityTest]
        public IEnumerator FourSeatsGuestUsesOriginalViewsAndWaitsForHost()
        {
            yield return OpenMenu();
            Room host = Peer();
            Assert.IsTrue(host.Host("房主", 0, true));
            host.Choose(Side.Angel);
            for (int i = 0; i < 2; i++)
            {
                Room other = Peer();
                Assert.IsTrue(other.Join("访客" + i, "127.0.0.1", host.Port));
                yield return Until(() => other.Me != null, "客人进房");
                other.Choose(i == 0 ? Side.Demon : Side.Angel);
            }
            var client = view.Room;
            Assert.IsTrue(client.Join("本机", "127.0.0.1", host.Port));
            yield return Until(() => client.LocalId == 4 && client.Me != null, "四号位进房");
            client.Choose(Side.Demon);
            var ally = peers.Single(p => p.LocalId == 2);
            yield return Until(() => client.Me.Team == Side.Demon && ally.Me.Team == Side.Demon, "两名梦恶魔选边");
            Assert.IsTrue(client.SelectLoadout(SceneRules.GaleId, client.Me.WeaponId));
            Assert.IsTrue(ally.SelectLoadout(SceneRules.GaleId, ally.Me.WeaponId));
            yield return Until(() => !client.SelectionPending && !ally.SelectionPending &&
                client.Game.Get(2).CharacterId == SceneRules.GaleId && host.Game.Get(4).CharacterId == SceneRules.GaleId, "客机与队友选角同步");
            foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
            {
                host.Pick(map);
                yield return Until(() => client.Game.Map == map && client.Me.Team == Side.Demon &&
                    peers.All(r => r.Game.Map == map && r.Game.State == Phase.Lobby), "同步四席");
                foreach (var peer in peers) if (!peer.IsHost) peer.SetReady(true);
                client.SetReady(true);
                yield return Until(() => host.Game.StartBlock == "", "四名玩家准备");
                Assert.IsTrue(host.Start());
                yield return Until(() => InBattle && peers.All(r => r.Game.State == Phase.Countdown), "客机载入");
                foreach (var peer in peers) peer.SceneLoaded(host.Game.Round);
                yield return Until(() => host.Game.State == Phase.Playing, "四人握手");
                BattleFrame frame = RemoteFrame(host);
                int localHits = 0;
                var localPlayer = DreamDreamGame.Active.LocalCharacter;
                System.Action recordHit = () => localHits++;
                localPlayer.HitTaken += recordHit;
                host.SetSceneFrame(host.Game.Round, frame.Encode());
                yield return Until(() => DreamDreamGame.Active?.GetHP() == 96, "客机复现四号位血量");
                Assert.AreEqual(0, localHits, "首帧同步不产生轻震");
                var game = DreamDreamGame.Active;
                CheckPlayers(4, 4);
                CheckGale(game.Player(4), true);
                CheckGale(game.Player(2), false);
                Assert.AreNotSame(game.Player(4).GetComponentInChildren<Animator>(), game.Player(2).GetComponentInChildren<Animator>());
                var localHealth = GameObject.Find("CurrentHP").GetComponent<Slider>();
                Assert.AreEqual(0.96f, localHealth.value, 0.001f, "左上血条应对应本机四号位");
                Assert.IsTrue(game.IsReplica);
                Assert.AreEqual(0, game.ActiveBullets.Count);
                var effects = GameObject.Find("Remote effects");
                Assert.IsNotNull(effects.GetComponentInChildren<BulletGameObject>());
                Assert.IsTrue(effects.GetComponentsInChildren<Collider>().All(c => !c.enabled));
                game.GameOver(2);
                game.LocalCharacter.SetHP(-100);
                Assert.AreEqual(96, game.GetHP());
                Assert.AreEqual(Phase.Playing, client.Game.State);
                if (map == Arena.Tiles)
                {
                    var tiles = (BlackAndWhiteRuleHandler)game.Rules;
                    controller.StateUpdate();
                    Assert.AreEqual(48, tiles.White);
                    Assert.AreEqual(48, tiles.Black);
                    Assert.AreEqual(2, tiles.OwnerAt(0));
                    Assert.AreEqual(1, tiles.OwnerAt(1));
                    Assert.AreEqual(45, tiles.Remaining);
                    var warning = Object.FindObjectsOfType<PatternAreaView>().Single();
                    Assert.AreEqual(new Vector3(6, 0, 1), warning.transform.position);
                    Assert.AreEqual(1.8f, warning.State.Radius);
                    Assert.AreEqual(0.7f, warning.State.Remaining);
                    Assert.IsTrue(warning.warning.activeSelf && !warning.impact.activeSelf);
                    Assert.AreEqual(2, effects.GetComponentsInChildren<BulletGameObject>().Length);
                    var star = effects.GetComponentsInChildren<BulletGameObject>().Single(v => v.name.StartsWith("DreamStar"));
                    Assert.IsNotNull(star.GetComponentInChildren<MeshRenderer>());
                    Assert.IsTrue(star.keepModelScale);
                    Assert.Less((star.transform.lossyScale - Vector3.one).sqrMagnitude, 0.0001f);
                    var boss = Object.FindObjectsOfType<PatternDreamer>().Single();
                    Assert.AreEqual(frame.SkillId, boss.SkillId);
                    Assert.AreEqual(frame.SkillTime, boss.SkillTime, .001f);
                    Assert.AreEqual(CastStage.Windup, boss.Stage);
                    Assert.IsFalse(boss.director.playableGraph.IsValid(), "客机采样动作，不启动发射轨");
                    Assert.Greater(warning.State.WarningEffect, 0);
                    Assert.Greater(warning.State.ImpactEffect, 0);
                    var layer = boss.patterns[0].layers[0];
                    Assert.IsNotNull(warning.transform.Find(layer.warningEffect.name + "(Clone)"));
                    game.Patterns.Emit(boss.patterns[0], boss.transform.position, Quaternion.identity, 0);
                    game.Patterns.Emit(boss.patterns[1], boss.transform.position, Quaternion.identity, 0);
                    Assert.IsEmpty(game.ActiveBullets);
                    Assert.AreEqual(1, Object.FindObjectsOfType<PatternAreaView>().Length);
                    var area = frame.Areas[0];
                    area.Remaining = 0f;
                    frame.Areas[0] = area;
                    host.SetSceneFrame(host.Game.Round, frame.Encode());
                    yield return Until(() => warning.impact.activeSelf && !warning.warning.activeSelf, "客机复现预警结算");
                    Assert.IsNotNull(warning.transform.Find(layer.impactEffect.name + "(Clone)"));
                    var oldEffect = warning.transform.Find(layer.warningEffect.name + "(Clone)");
                    Assert.IsTrue(oldEffect == null || !oldEffect.gameObject.activeSelf);
                    Assert.AreEqual(96, game.GetHP(), "客机不能重复结算");
                    var flash = warning.impact.GetComponent<MeshFilter>();
                    var circleMesh = flash.sharedMesh;
                    area.Id++;
                    area.Remaining = 1f;
                    area.Range = AreaRange.Rectangle(2f, 6f, 72f);
                    frame.Areas[0] = area;
                    host.SetSceneFrame(host.Game.Round, frame.Encode());
                    yield return Until(() => warning.State.Id == area.Id && warning.warning.activeSelf, "客机从圆形切换成旋转矩形");
                    Assert.AreNotSame(circleMesh, flash.sharedMesh);
                    Assert.AreEqual(72f, warning.transform.eulerAngles.y, 0.01f);
                    Assert.AreEqual(6f, flash.sharedMesh.bounds.size.z, 0.001f);
                    var rectangleMesh = flash.sharedMesh;
                    area.Range = AreaRange.Ring(2f, 1f);
                    area.Remaining = 0f;
                    frame.Areas[0] = area;
                    host.SetSceneFrame(host.Game.Round, frame.Encode());
                    yield return Until(() => warning.State.Range.Shape == AreaShape.Ring && warning.impact.activeSelf, "同一编号也要刷新几何");
                    Assert.AreSame(rectangleMesh, flash.sharedMesh);
                    Assert.AreEqual(4f, flash.sharedMesh.bounds.size.z, 0.001f);
                    Assert.AreEqual(96, game.GetHP(), "非圆形预警也只能由房主结算");
                    area.Radius = 1.8f;
                    frame.Areas[0] = area;
                    host.SetSceneFrame(host.Game.Round, frame.Encode());
                    yield return Until(() => flash.sharedMesh == circleMesh, "客机恢复圆形原网格");
                    Assert.AreEqual(new Vector3(1.8f, 1f, 1.8f), warning.transform.localScale);
                }
                else if (map == Arena.Domino)
                {
                    var domino = (DominoRuleHandler)game.Rules;
                    Assert.IsNotNull(domino.FinalPiece);
                    Assert.AreEqual(1, domino.StandingCount);
                    Assert.IsTrue(Object.FindObjectsOfType<DominoPiece>().Any(p => p.State == DominoState.Fallen));
                    Assert.IsNull(game.LocalCharacter.GetComponent<DominoPlayerBody>());
                }
                else
                {
                    Assert.IsFalse(game.GetDreamer().enabled);
                    Assert.AreEqual(65, game.GetCurrentSan());
                    Assert.AreEqual(1, ((CockroachesSeaRuleHandler)game.Rules).CurrentNum);
                    Assert.IsFalse(effects.GetComponentInChildren<CockroachAI>().enabled);
                }
                if (map != Arena.Tiles) Assert.IsEmpty(Object.FindObjectsOfType<PatternDreamer>());
                Assert.AreEqual(0, localHits, "重复同步和客机自行改血不会触发镜头");
                if (map == Arena.Tiles)
                {
                    yield return CheckGuestCamera(host, frame);
                    Assert.AreEqual(1, localHits, "只计入本机实际受击");
                }
                var local = frame.Actors[3];
                local.Hp = 0;
                frame.Actors[3] = local;
                frame.Bullets.Clear();
                frame.Areas.Clear();
                host.SetSceneFrame(host.Game.Round, frame.Encode());
                yield return Until(() => game.LocalCharacter.IsDead, "同步倒地和表现回收");
                Assert.IsEmpty(Object.FindObjectsOfType<PatternAreaView>());
                Assert.AreEqual(0f, localHealth.value, 0.001f, "本机倒地时血条应归零");
                Assert.IsNull(effects.GetComponentInChildren<BulletGameObject>());
                local.Hp = 100;
                frame.Actors[3] = local;
                if (map == Arena.Domino)
                {
                    frame.Slots = 15;
                    frame.Filled = 0;
                    frame.Connected = false;
                    frame.Cascading = true;
                    var final = frame.Pieces[0];
                    final.State = (byte)DominoState.Falling;
                    frame.Pieces[0] = final;
                }
                host.SetSceneFrame(host.Game.Round, frame.Encode());
                yield return Until(() => !game.LocalCharacter.IsDead, "由房主复活");
                localPlayer.HitTaken -= recordHit;
                Assert.AreEqual(map == Arena.Tiles ? 2 : 1, localHits, "倒地算一次受击，复活不重复触发");
                Assert.AreEqual(1f, localHealth.value, 0.001f, "四号位复活后本机血条应恢复");
                Side winner = map == Arena.Tiles ? Side.None : Side.Angel;
                host.FinishScene(host.Game.Round, winner);
                if (map == Arena.Tiles)
                {
                    host.Rematch();
                    host.Pick(Arena.Domino);
                }
                yield return Until(() => ShowingResult((int)winner), "房主下发结算");
                if (map == Arena.Domino)
                {
                    Assert.AreEqual("剩余立牌 / 总槽位", GameObject.Find("Stat0Title").GetComponent<Text>().text);
                    Assert.AreEqual("0 / 15", GameObject.Find("Stat0Value").GetComponent<Text>().text);
                    Assert.AreEqual("已触发连锁", GameObject.Find("Stat1Value").GetComponent<Text>().text);
                    Assert.AreEqual("已开始倒下", GameObject.Find("Stat2Value").GetComponent<Text>().text);
                }
                if (map == Arena.Tiles)
                {
                    yield return Until(() => client.Game.State == Phase.Lobby && client.Game.Map == Arena.Domino, "房主已回房换图");
                    yield return null;
                    controller.StateUpdate();
                    Assert.IsTrue(ShowingResult(0), "房主快速回房后，客机应看见上一局平局");
                    Assert.AreEqual("黑白块", GameObject.Find("ResultMap").GetComponent<Text>().text);
                    Assert.AreEqual("48", GameObject.Find("Stat0Value").GetComponent<Text>().text);
                    Assert.AreEqual("48", GameObject.Find("Stat1Value").GetComponent<Text>().text);
                    Assert.AreEqual("0", GameObject.Find("Stat2Value").GetComponent<Text>().text);
                }
                else host.Rematch();
                yield return Until(() => view.InLobby && client.Game.State == Phase.Lobby, "客机保留连接");
                Assert.AreEqual(4, client.LocalId);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator EditorPracticeUsesOriginalPlayersAndTiles()
        {
            yield return OpenMenu();
            view.Session.OpenPractice("试玩");
            Assert.IsTrue(view.Session.Practicing, view.Session.Error);
            Assert.IsFalse(view.Session.Duo);
            var host = view.Room;
            host.Pick(Arena.Tiles);
            host.Choose(Side.Demon);
            yield return Until(() => host.Game?.StartBlock == "", "陪练选边并准备");
            Assert.AreEqual(Side.Angel, host.Game.Get(2).Team);
            Assert.IsTrue(host.Start());
            yield return Until(() => InBattle && host.FrameSequence > 0 && host.Game.State == Phase.Playing, "陪练进入原黑白块场景");
            CheckPlayers(1, 2);
            var guest = DreamDreamGame.Active.Player(2);
            var tiles = (BlackAndWhiteRuleHandler)DreamDreamGame.Active.Rules;
            yield return Until(() => Vector3.Distance(guest.transform.position, guest.SpawnPoint) > 0.5f &&
                Enumerable.Range(0, 96).Any(i => tiles.OwnerAt(i) != 1 + (i / 12 + i % 12) % 2), "陪练用原角色移动并翻面");
            host.CancelScene("结束本机试玩");
            yield return Until(() => view.InLobby && DreamDreamGame.Active == null && host.Game?.StartBlock == "", "陪练回房重新准备");
            Assert.AreEqual(1f, Time.timeScale);
            view.Session.Leave();
            Assert.IsFalse(view.Session.Practicing);
            Assert.IsNull(host.Game);
        }
#endif

        [UnityTest]
        public IEnumerator DisconnectWhileLoadingRestoresClockAndRoom()
        {
            yield return OpenMenu();
            var host = view.Room;
            Assert.IsTrue(host.Host("房主", 0, true));
            host.Choose(Side.Angel);
            var guest = Peer();
            Assert.IsTrue(guest.Join("客人", "127.0.0.1", host.Port));
            yield return Until(() => guest.Me != null, "进入房间");
            guest.Choose(Side.Demon);
            guest.SetReady(true);
            yield return Until(() => host.Game.StartBlock == "", "准备");
            Assert.IsTrue(host.Start());
            yield return Until(() => InBattle && Time.timeScale == 0, "等待客机载入");
            guest.Leave();
            yield return Until(() => view.InLobby && host.Game.State == Phase.Lobby, "载入中掉线回房");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(1, host.Game.Count());
            Assert.IsNull(DreamDreamGame.Active);
            Assert.IsNull(Object.FindObjectOfType<ICharacter>());
        }
    }
}
