using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    internal enum Motif { Sky, Portal, Light, Orbit, Swarm, Domino, Tiles, Summit, Star }

    internal sealed class DreamArt : MaskableGraphic
    {
        [SerializeField] internal Motif MotifId;
        [SerializeField, Tooltip("指定图片替换默认图案；留空使用可缩放的内置图案。")]
        private Sprite customImage;
        public override Texture mainTexture => customImage != null ? customImage.texture : base.mainTexture;
        private VertexHelper mesh;
        private Vector2 center;
        private float sx, sy;
        private static readonly Color Pearl = MenuPage.Tint(0xF0FBFF);
        private static readonly Color Ice = MenuPage.Tint(0x85F2F2);
        private static readonly Color Sun = MenuPage.Tint(0xFFE19B);
        private static readonly Color Deep = MenuPage.Tint(0x192949);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            if (customImage != null)
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(customImage);
                vh.AddVert(new Vector3(rect.xMin, rect.yMin), color, new Vector2(uv.x, uv.y));
                vh.AddVert(new Vector3(rect.xMin, rect.yMax), color, new Vector2(uv.x, uv.w));
                vh.AddVert(new Vector3(rect.xMax, rect.yMax), color, new Vector2(uv.z, uv.w));
                vh.AddVert(new Vector3(rect.xMax, rect.yMin), color, new Vector2(uv.z, uv.y));
                vh.AddTriangle(0, 1, 2);
                vh.AddTriangle(2, 3, 0);
                return;
            }
            mesh = vh;
            center = rect.center;
            sx = sy = Mathf.Min(rect.width / 320f, rect.height / 240f);
            switch (MotifId)
            {
                case Motif.Sky: sx = rect.width / 1280f; sy = rect.height / 720f; Sky(); break;
                case Motif.Portal: Portal(); break;
                case Motif.Light: Light(); break;
                case Motif.Orbit: Orbit(); break;
                case Motif.Swarm: Swarm(); break;
                case Motif.Domino: Domino(); break;
                case Motif.Tiles: Tiles(); break;
                case Motif.Summit: Summit(); break;
                case Motif.Star: Spark(0, 0, 115, color); break;
            }
            mesh = null;
        }

        private static Color Fade(Color c, float alpha) { c.a = alpha; return c; }
        private static Color Ink(int rgb, float alpha = 1) => Fade(MenuPage.Tint(rgb), alpha);
        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private void Vertex(Vector2 p, Color c)
        {
            mesh.AddVert(new Vector3(center.x + p.x * sx, center.y + p.y * sy), c, Vector2.zero);
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color bottom, Color top)
        {
            int n = mesh.currentVertCount;
            Vertex(a, bottom); Vertex(b, bottom); Vertex(c, top); Vertex(d, top);
            mesh.AddTriangle(n, n + 1, n + 2); mesh.AddTriangle(n, n + 2, n + 3);
        }

        private void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var d = b - a;
            var normal = V(-d.y, d.x).normalized * (width / 2);
            Quad(a - normal, b - normal, b + normal, a + normal, c, c);
        }

        private static Vector2 Oval(float x, float y, float w, float h, float a, float lean)
        {
            float u = w * Mathf.Cos(a);
            return V(x + u, y + h * Mathf.Sin(a) + lean * u);
        }

        private void Glow(float x, float y, float w, float h, Color inner, Color outer, int steps = 44)
        {
            int start = mesh.currentVertCount;
            Vertex(V(x, y), inner);
            for (int i = 0; i <= steps; i++)
            {
                Vertex(Oval(x, y, w, h, i * 2 * Mathf.PI / steps, 0), outer);
                if (i > 0) mesh.AddTriangle(start, start + i, start + 1 + i);
            }
        }

        private void Arc(float x, float y, float w, float h, float start, float end, float weight, Color c, float lean = 0)
        {
            int steps = Mathf.Max(12, Mathf.CeilToInt((end - start) / (w > 300 ? 2 : 5)));
            var p = Oval(x, y, w, h, start * Mathf.Deg2Rad, lean);
            for (int i = 1; i <= steps; i++)
            {
                var next = Oval(x, y, w, h, Mathf.Lerp(start, end, i / (float)steps) * Mathf.Deg2Rad, lean);
                Line(p, next, weight, c);
                p = next;
            }
        }

        private void Spark(float x, float y, float r, Color c)
        {
            var l = V(x - r * 0.72f, y); var h = V(x + r * 0.72f, y);
            var a = V(x - r * 0.16f, y + r * 0.17f); var b = V(x + r * 0.16f, y + r * 0.17f);
            var d = V(x - r * 0.16f, y - r * 0.17f); var e = V(x + r * 0.16f, y - r * 0.17f);
            Quad(d, e, b, a, c, c);
            Quad(l, d, a, a, c, c); Quad(e, h, b, b, c, c);
            Quad(a, b, V(x, y + r), V(x, y + r), c, c);
            Quad(V(x, y - r), V(x, y - r), e, d, c, c);
        }

        private void Sky()
        {
            Quad(V(-640, -360), V(640, -360), V(640, 360), V(-640, 360), Ink(0x464387), Ink(0x08142E));
            Glow(-290, 30, 610, 470, Ink(0x25869E, .48f), Ink(0x215493, 0));
            Glow(490, -75, 390, 430, Ink(0x8266C0, .26f), Ink(0x7963C2, 0));
            Arc(-80, 20, 835, 288, 5, 162, 1, Fade(Ice, .12f), .24f);
            Arc(80, 48, 857, 246, 200, 355, 1.2f, Fade(Pearl, .1f), .32f);
            uint seed = 8739;
            for (int i = 0; i < 160; i++)
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                float x = (seed >> 16) % 1280 - 640f;
                float y = seed % 620 - 250f;
                var c = Fade(i % 7 == 0 ? Sun : Pearl, .24f + .1f * (i % 6));
                if (i % 15 == 0) Spark(x, y, 5 + i % 7, c);
                else Glow(x, y, 1.1f + i % 2, 1.1f + i % 2, c, Fade(c, .1f), 6);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = -520 + i * 240, y = 260 - (i * 117 % 274);
                Quad(V(x - 1, y), V(x + 1, y), V(x + 130, y + 60), V(x + 130, y + 60), Fade(Ice, .62f), Fade(Ice, 0));
            }
            for (int layer = 0; layer < 4; layer++)
            {
                var c = Color.Lerp(Ink(0x354C80), Ink(0x0D1734), layer / 3f);
                var a = V(-640, -110 - layer * 59);
                for (int i = 1; i <= 64; i++)
                {
                    float x = i * 20 - 640;
                    float y = -205 - layer * 46 + Mathf.Abs(x) * .136f + 26 * Mathf.Sin(.016f * x + layer * 3) + 11 * Mathf.Sin(.04f * x + layer);
                    var b = V(x, y);
                    Quad(V(a.x, -360), V(b.x, -360), b, a, Ink(0x0E1935), c);
                    a = b;
                }
            }
            Glow(-280, -255, 410, 86, Ink(0x64C9EB, .2f), Ink(0x4ACBD9, 0));
        }

        private void Orbit()
        {
            Glow(0, 0, 136, 110, Fade(Ice, .31f), Fade(Ice, 0));
            Arc(0, 0, 86, 86, 10, 205, 1, Fade(Ice, .63f));
            Arc(0, 0, 86, 86, 224, 358, 1, Fade(Ice, .42f));
            Arc(0, 0, 123, 34, 0, 360, 1, Fade(Sun, .78f), .33f);
            Spark(105, 52, 9, Sun); Spark(-81, -53, 7, Ice); Spark(-57, 71, 5, Pearl);
        }

        private void Portal()
        {
            Orbit();
            Arc(0, -1, 98, 98, 40, 173, .65f, Fade(Pearl, .45f));
            Glow(0, 8, 54, 54, Ink(0xB7F8ED), Ink(0x3689B0));
            Quad(V(-54, -58), V(54, -58), V(54, 8), V(-54, 8), Ink(0xDCFFF1), Ink(0x559EC4));
            Arc(0, 8, 54, 54, 0, 180, 3, Sun);
            Arc(0, 8, 61, 61, 0, 180, 1, Fade(Pearl, .8f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Line(V(54 * sign, 8), V(54 * sign, -60), 3, Sun);
                Line(V(61 * sign, 8), V(61 * sign, -60), 1, Pearl);
                Line(V(75 * sign, 8), V(75 * sign, -42), .8f, Fade(Ice, .7f));
                Spark(75 * sign, 11, 5, Ice);
                Glow(86 * sign, -52, 44, 11, Ink(0x93D9E4), Ink(0x4878A6));
                Glow(119 * sign, -60, 36, 14, Ink(0x8DC5DA), Ink(0x3A6996));
                Glow(83 * sign, -69, 54, 16, Ink(0x679FC4), Ink(0x294774));
            }
            Glow(-5, 14, 29, 29, Sun, Ink(0xFFF3CE));
            Glow(4, 21, 26, 26, Ink(0x397EA9), Ink(0x5AA7C5));
            Spark(13, 12, 11, Pearl); Spark(-4, 25, 5, Sun); Spark(0, 78, 15, Sun);
            for (int i = 0; i < 6; i++)
            {
                float y = -52 - i * 10, w = 30 + 6 * i;
                Quad(V(-w - 5, y - 5), V(w + 5, y - 5), V(w, y), V(-w, y), Ink(0x5DA6C4), Pearl);
                Quad(V(-w - 5, y - 10), V(w + 5, y - 10), V(w + 5, y - 5), V(-w - 5, y - 5), Deep, Ink(0x3C6697));
            }
            for (int i = 0; i < 4; i++) Spark(100 + 12 * i, -25 + 10 * i, 2 + i % 3, Ice);
        }

        private void Light()
        {
            Orbit();
            Arc(0, 70, 41, 11, 0, 360, 3, Sun);
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                float y = 36 - 13 * i, tip = s * (133 - 19 * i);
                var low = V(25 * s, -34 - 9 * i);
                Quad(low, V(tip - 13 * s, y - 26), V(tip, y + 7), V(26 * s, y - 25), Ink(0x4D94BE), Pearl);
            }
            Quad(V(0, -87), V(52, -2), V(0, 51), V(-52, -2), Ink(0xDE8F52), Sun);
            Quad(V(0, -76), V(44, -2), V(0, 43), V(-44, -2), Ink(0x205DA2), Ink(0x142956));
            Spark(0, -9, 42, Sun); Spark(0, -9, 24, Pearl);
        }

        private void Tiles()
        {
            for (int x = 0; x < 6; x++)
            for (int z = 0; z < 4; z++)
            {
                float u = (x - z - 1) * 28, v = (4 - x - z) * 16;
                var a = V(u - 26, v); var b = V(u, v - 14); var c = V(u + 26, v);
                var t = (x + z) % 2 == 0 ? Pearl : Deep;
                Quad(a - V(0, 11), b - V(0, 11), b, a, Deep, Ink(0x678EBE));
                Quad(b - V(0, 11), c - V(0, 11), c, b, Deep, Ink(0x476499));
                Quad(a, b, c, V(u, v + 14), t, t == Pearl ? Ice : Ink(0x40537F));
            }
            Spark(45, 71, 12, Sun); Spark(-85, 38, 6, Ice);
        }

        private void Domino()
        {
            for (int i = 0; i < 5; i++)
            {
                float u = -85 + 41 * i, v = -85 + i * 10;
                var dx = V(30, -9); var dy = V(44 - 11 * i, 79 + 11 * i);
                var a = V(u, v); var d = V(-11, 6);
                Quad(a, a + dx, a + dx + dy, a + dy, i == 4 ? Ink(0xDA8C4D) : Ink(0x5E9BC6), i == 4 ? Sun : Pearl);
                Quad(a + d, a, a + dy, a + dy + d, Deep, Ink(0x44629B));
                Quad(a + dy + d, a + dy, a + dx + dy, a + dx + dy + d, Pearl, Pearl);
                Line(a + dy * .5f, a + dx + dy * .5f, 1, Deep);
                foreach (float t in new[] { .25f, .75f })
                {
                    var p = a + dx * .5f + dy * t;
                    Glow(p.x, p.y, 4, 5, Deep, Deep, 12);
                }
            }
            Spark(-88, 46, 12, Sun); Spark(-69, 59, 5, Ice);
        }

        private void Swarm()
        {
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 85, y = i == 1 ? 2 : -20, r = i == 1 ? 41 : 20;
                var col = i == 1 ? Sun : Ice;
                Glow(x, y, r * 2, r * 2, Fade(col, .32f), Fade(col, 0));
                for (int s = -1; s <= 1; s += 2)
                {
                    Line(V(x + s * r * .2f, y + r), V(x + s * r, y + r * 2.1f), 2, col);
                    for (int j = -1; j <= 1; j++)
                    {
                        float t = y + j * r * .65f;
                        Line(V(x, t), V(x + s * r * 1.11f, t), 3, col);
                        Line(V(x + s * r * 1.11f, t), V(x + s * r * 1.45f, t - r * .23f), 3, col);
                    }
                }
                Glow(x, y, r * .8f, r * 1.3f, Deep, col);
                Glow(x, y - r * .1f, r * .69f, r * 1.02f, Ink(0x345C8C), Deep);
                Line(V(x, y - r), V(x, y + r * .6f), 2, col);
                for (int s = -1; s <= 1; s += 2) Glow(x + s * .24f * r, y + .72f * r, 3, 4, Pearl, Pearl, 8);
            }
        }

        private void Summit()
        {
            Glow(-34, 42, 49, 49, Pearl, Sun);
            for (int i = 0; i < 3; i++)
            {
                float x = 66 - 72 * i, y = 91 - 29 * i;
                var peak = V(x, y);
                Quad(V(x - 73, -73), V(x, -95), peak, peak, Deep, Ice);
                Quad(V(x, -95), V(x + 69, -63), peak, peak, Deep, Ink(0x6383BC));
                Quad(V(x - 13, y - 26), V(x, y - 17), V(x + 12, y - 26), peak, Pearl, Ice);
            }
        }
    }
}
