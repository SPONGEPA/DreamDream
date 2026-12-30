using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    internal sealed class MenuPage : MonoBehaviour
    {
        internal static Color Tint(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        internal static readonly Color White = Tint(0xFFF7EE), Soft = Tint(0xC7DBF4), Gold = Tint(0xFFE074),
            Blue = Tint(0x72DFFF), Pink = Tint(0xFF82B4), Ink = Tint(0x172C4C), Card = Tint(0x172C4C),
            Edge = Tint(0x45436F), Raised = Tint(0x304E80);
        internal static Font CreateFont() => Font.CreateDynamicFontFromOSFont(new[]
            { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 24);

        [SerializeField] internal RectTransform root;
        [SerializeField] internal RectTransform floating;
        [SerializeField, Min(0)] private float floatHeight = 5;
        internal RectTransform Root => root;
        internal bool Compact => Screen.width < 690 || Screen.height < 385;
        internal Action<bool> SizeChanged;
        private readonly Dictionary<Button, UnityAction> listeners = new Dictionary<Button, UnityAction>();
        private CanvasGroup group;
        private bool compact;
        private Vector2 home;
        private float appeared, opacity;
        private bool fading;

        private void Awake()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        internal static MenuPage Scene()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var owner in scene.GetRootGameObjects())
            {
                var page = owner.GetComponentInChildren<MenuPage>();
                if (page != null) return page.Open();
            }
            throw new InvalidOperationException($"场景 {scene.name} 缺少已绑定的菜单 Canvas");
        }

        internal static MenuPage Overlay(string asset = "PersonalMenu")
        {
            var prefab = Resources.Load<GameObject>("UI/DreamMenu/" + asset);
            if (prefab == null || !prefab.TryGetComponent<MenuPage>(out var template))
                throw new InvalidOperationException($"缺少菜单预制体 UI/DreamMenu/{asset}");
            var page = Instantiate(template);
            page.name = asset;
            return page.Open();
        }

        private MenuPage Open()
        {
            if (root == null || !root.TryGetComponent(out group))
                throw new InvalidOperationException($"{name} 未绑定 DreamMenu 或 CanvasGroup");
            group.interactable = group.blocksRaycasts = true;
            compact = Compact;
            appeared = Time.unscaledTime;
            if (!fading) opacity = group.alpha;
            fading = true;
            group.alpha = opacity * .45f;
            if (floating != null) home = floating.anchoredPosition;
            root.gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return this;
        }

        internal void Bind(Button button, Action click)
        {
            if (listeners.TryGetValue(button, out var previous)) button.onClick.RemoveListener(previous);
            UnityAction listener = () =>
            {
                if (group.interactable && button.isActiveAndEnabled && button.interactable) click();
            };
            listeners[button] = listener;
            button.onClick.AddListener(listener);
        }

        private void Update()
        {
            if (group == null) return;
            if (compact != Compact)
            {
                compact = Compact;
                SizeChanged?.Invoke(compact);
            }
            float t = Time.unscaledTime - appeared;
            if (floating != null && floatHeight > 0) floating.anchoredPosition = home + Vector2.up * (floatHeight * Mathf.Sin(t * 1.55f));
            if (!fading) return;
            fading = t < .18f;
            group.alpha = fading ? opacity * Mathf.SmoothStep(.45f, 1, t / .18f) : opacity;
        }

        internal void Seal()
        {
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        internal static void Style(Button button, Color color, bool primary = false)
        {
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, primary ? White : Blue, primary ? .36f : .42f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(color, Ink, .32f);
            colors.disabledColor = Edge;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .09f;
            button.colors = colors;
        }
    }
}
