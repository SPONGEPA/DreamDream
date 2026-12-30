using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    internal sealed class DreamToyButton : BaseMeshEffect, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        private Button button;
        private bool hovered, selected, held, focused, pressed;
        private float submitUntil, started, from, depth;

        protected override void OnEnable()
        {
            button = GetComponent<Button>();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            hovered = selected = held = focused = pressed = false;
            submitUntil = started = from = depth = 0;
            base.OnDisable();
        }

        public void OnPointerEnter(PointerEventData e) => hovered = true;
        public void OnPointerExit(PointerEventData e) => hovered = false;
        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && button.IsInteractable()) held = true;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) held = false;
        }

        public void OnSubmit(BaseEventData e)
        {
            if (button.IsInteractable()) submitUntil = Time.unscaledTime + .075f;
        }

        private void LateUpdate()
        {
            bool enabledInput = button.isActiveAndEnabled && button.IsInteractable();
            if (!enabledInput)
            {
                held = false;
                submitUntil = 0;
            }
            float now = Time.unscaledTime;
            bool focus = enabledInput && (hovered || selected);
            bool down = enabledInput && ((held && hovered) || now < submitUntil);
            if (down != pressed)
            {
                from = depth;
                started = now;
                pressed = down;
            }
            float target = down ? 3 : 0;
            if (focus == focused && depth == target) return;
            focused = focus;
            float t = Mathf.Clamp01((now - started) / (down ? .06f : .12f));
            float u = 1 - t;
            depth = down ? Mathf.Lerp(from, target, t * (2 - t)) : from * u * u * (1 - 2.4f * t);
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            if (depth != 0)
            {
                UIVertex v = default;
                for (int i = 0; i < mesh.currentVertCount; i++)
                {
                    mesh.PopulateUIVertex(ref v, i);
                    v.position.y -= depth;
                    mesh.SetUIVertex(v, i);
                }
            }
            if (!focused || !(graphic is Image image) || image.sprite == null) return;
            Rect rect = graphic.GetPixelAdjustedRect();
            float radius = Mathf.Min(image.sprite.border.x / image.pixelsPerUnitMultiplier,
                .5f * Mathf.Min(rect.width, rect.height));
            if (radius <= 3) return;
            Color32 color = MenuPage.Blue;
            Rect textureRect = image.sprite.textureRect;
            var uv = new Vector2(textureRect.center.x / image.sprite.texture.width,
                (textureRect.yMax - 1) / image.sprite.texture.height);
            float outer = radius + 3;
            float inner = radius;
            int first = mesh.currentVertCount;
            const int steps = 8;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 center = new Vector2(corner == 0 || corner == 3 ? rect.xMax - radius : rect.xMin + radius,
                    (corner < 2 ? rect.yMax - radius : rect.yMin + radius) - depth);
                for (int j = 0; j <= steps; j++)
                {
                    float angle = (corner + (float)j / steps) * Mathf.PI * .5f;
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    int a = mesh.currentVertCount;
                    int b = corner == 3 && j == steps ? first : a + 2;
                    mesh.AddVert(center + dir * outer, color, uv);
                    mesh.AddVert(center + dir * inner, color, uv);
                    mesh.AddTriangle(a, a + 1, b);
                    mesh.AddTriangle(b, a + 1, b + 1);
                }
            }
        }
    }
}
