using System;
using UnityEngine;

namespace DreamNet
{
    internal sealed class UnityDuelCanvas : DuelCanvas, IDisposable
    {
        private readonly Font systemFont;
        internal Font LobbyFont => systemFont != null ? systemFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private GUIStyle label, input;
        private bool painting;

        public UnityDuelCanvas()
        {
            systemFont = Script.SelectPage.MenuPage.CreateFont();
        }

        public static Color Tint(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        public static float Scale
        {
            get { return Mathf.Max(0.01f, Mathf.Min(Screen.width / (float)Width, Screen.height / (float)Height)); }
        }

        private void PrepareStyles()
        {
            Font font = LobbyFont;
            label = new GUIStyle(GUI.skin.label)
            {
                font = font, padding = new RectOffset(), richText = false, wordWrap = false, clipping = TextClipping.Clip
            };
            input = new GUIStyle(GUI.skin.textField)
            {
                font = font, fontSize = 19, padding = new RectOffset(), border = new RectOffset(),
                richText = false, wordWrap = false, alignment = TextAnchor.MiddleLeft
            };
            foreach (GUIStyleState state in new[] { input.normal, input.focused, input.hover, input.active })
            {
                state.background = null;
                state.textColor = Tint(Palette.Paper);
            }
        }

        public void Render(DuelScreen screen)
        {
            if (label == null) PrepareStyles();
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            float scale = Scale;
            var offset = new Vector3((Screen.width - Width * scale) * 0.5f, (Screen.height - Height * scale) * 0.5f, 0);
            Event e = Event.current;
            painting = e.type == EventType.Repaint;
            MouseX = (e.mousePosition.x - offset.x) / scale;
            MouseY = (e.mousePosition.y - offset.y) / scale;
            Time = UnityEngine.Time.realtimeSinceStartupAsDouble;
            try
            {
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1));
                GUI.color = Color.white;
                screen.Draw(this, "主菜单");
                if (e.type == EventType.MouseDown && e.button == 0 && screen.HasAction(MouseX, MouseY))
                {
                    GUI.FocusControl(null);
                    screen.Click(MouseX, MouseY);
                    e.Use();
                }
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
            }
        }

        public override void Box(float x, float y, float width, float height, int color, float radius = 0)
        {
            if (painting && width > 0 && height > 0)
                GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Tint(color), 0, radius);
        }

        public override void Text(string value, float x, float y, float width, float height, int size, int color, bool bold = false, int align = 0)
        {
            if (!painting || string.IsNullOrEmpty(value)) return;
            label.normal.textColor = Tint(color);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.fontSize = size;
            label.alignment = align == 0 ? TextAnchor.MiddleLeft : align == 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            GUI.Label(new Rect(x, y, width, height), value, label);
        }

        public override string Field(bool isAddress, string value, int x, int y, int width, int height)
        {
            GUI.SetNextControlName(isAddress ? "Room IP" : "Display Name");
            return GUI.TextField(new Rect(x, y, width, height), value, isAddress ? 15 : 10, input);
        }

        public override void Stage(Match match, int localId, bool duo)
        {
            if (!painting || match.Map != Arena.Domino) return;
            for (int i = 0; i < match.Cards.Length; i++)
            {
                Card card = match.Cards[i];
                if (card.Shield == 0 || card.Down) continue;
                Point slot = Board.Slot(i);
                Box(X(slot.X) - 15, Y(slot.Z) + 20, 30, 5, Palette.Ink, 2);
                Box(X(slot.X) - 14, Y(slot.Z) + 21, 28 * card.Shield / (10f * Match.Rate), 3, Palette.Gold, 1);
            }
        }

        public void Dispose()
        {
            if (systemFont != null) UnityEngine.Object.Destroy(systemFont);
        }
    }
}
