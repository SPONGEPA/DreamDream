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
        internal static readonly Color White = Tint(0xF4F8FF), Soft = Tint(0xB8CDE8), Gold = Tint(0xFFD28A),
            Blue = Tint(0x83EEE9), Pink = Tint(0xFFA6BC), Ink = Tint(0x0E1C39), Card = Tint(0x172C4C),
            Edge = Tint(0x39537A), Raised = Tint(0x284365);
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
            opacity = group.alpha;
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
            if (t < .26f || group.alpha != opacity) group.alpha = opacity * Mathf.SmoothStep(.8f, 1, t / .25f);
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
