using System;

namespace DreamNet
{
    public static class Palette
    {
        public const int Ink = 0x0D1527, Card = 0x17253C, Raised = 0x213451, Edge = 0x354C68;
        public const int Paper = 0xF1F7FF, Mist = 0xA9BFD9, Muted = 0x7F99B9;
        public const int Angel = 0x68E8F2, Demon = 0xFF8C9F, Gold = 0xFFD489, Purple = 0xAD9DF9;
        public const int Ice = 0xE6F1F8, Coal = 0x202C44, Ground = 0xB6C8D9, Slate = 0x617C96;

        public static int Team(Side side)
        {
            return side == Side.Angel ? Angel : side == Side.Demon ? Demon : Mist;
        }

        public static int Mix(int a, int b, float weight)
        {
            weight = Math.Min(1, Math.Max(0, weight));
            int color = 0;
            for (int i = 0; i <= 16; i += 8)
                color |= (int)(((a >> i) & 255) * (1 - weight) + ((b >> i) & 255) * weight) << i;
            return color;
        }
    }

    public abstract class DuelCanvas
    {
        public const int Width = 1280, Height = 720;
        public const int Left = 40, Top = 84, Unit = 37;
        public const int Right = Left + Unit * Board.Width, Bottom = Top + Unit * Board.Depth;
        public float MouseX, MouseY;
        public double Time;

        public abstract void Box(float x, float y, float width, float height, int color, float radius = 0);
        public abstract void Text(string value, float x, float y, float width, float height, int size, int color, bool bold = false, int align = 0);
        public abstract string Field(bool isAddress, string value, int x, int y, int width, int height);
        public abstract void Stage(Match match, int localId, bool duo);

        public static float X(float x) { return Left + Unit * x; }
        public static float Y(float z) { return Bottom - Unit * z; }

        public void Dot(float x, float y, float r, int color)
        {
            Box(x - r, y - r, r * 2, r * 2, color, r);
        }

        public void Center(string text, float x, float y, float w, float h, int size, int color, bool bold = false)
        {
            Text(text, x, y, w, h, size, color, bold, 1);
        }

        public void Avatar(float x, float y, float size, Side team)
        {
            bool angel = team == Side.Angel;
            int accent = Palette.Team(team);
            int shadow = angel ? 0x3797BF : 0xB44972;
            int face = angel ? Palette.Paper : 0x4B315D;
            float s = size;
            for (int k = -1; k <= 1; k += 2)
            {
                if (angel)
                {
                    Dot(x + k * 0.96f * s, y - 0.04f * s, s * 0.46f, shadow);
                    Dot(x + k * 1.15f * s, y - s * 0.27f, s * 0.38f, Palette.Paper);
                    Dot(x + k * 0.97f * s, y + 0.18f * s, s * 0.29f, 0xBCE5FC);
                }
                else
                {
                    Dot(x + k * 0.66f * s, y - s * 0.76f, s * 0.32f, shadow);
                    Dot(x + k * 0.8f * s, y - s * 0.97f, s * 0.23f, accent);
                    Dot(x + k * 0.82f * s, y - s * 1.16f, s * 0.11f, Palette.Gold);
                }
            }
            Dot(x, y + s * 0.1f, s, Palette.Ink);
            Dot(x, y, s * 0.95f, shadow);
            Dot(x, y - s * 0.09f, s * 0.93f, accent);
            Box(x - s * 0.72f, y - s * 0.47f, s * 1.44f, s * 0.98f, face, s * 0.48f);
            for (int k = -1; k <= 1; k += 2)
                Box(x + k * s * 0.29f - s * 0.085f, y - s * 0.14f, s * 0.17f, s * 0.37f, angel ? Palette.Coal : Palette.Gold, s * 0.08f);
            if (angel)
            {
                Box(x - s * 0.65f, y - s * 1.35f, s * 1.3f, s * 0.38f, Palette.Gold, s * 0.19f);
                Box(x - s * 0.48f, y - s * 1.24f, s * 0.96f, s * 0.16f, Palette.Ink, s * 0.08f);
            }
        }

        public void MapIcon(Arena map, float x, float y, float scale)
        {
            if (map == Arena.Tiles)
            {
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 3; j++)
                        Box(x + (i - 2) * scale, y + (j - 1.5f) * scale, scale - 1, scale - 1, (i + j) % 2 == 0 ? Palette.Paper : Palette.Slate, 2);
            }
            else if (map == Arena.Domino)
            {
                for (int i = 0; i < 4; i++)
                {
                    float h = scale * (1.6f + i * 0.52f);
                    Box(x + (i - 2) * scale, y + 1.5f * scale - h, scale * 0.74f, h, i == 3 ? Palette.Gold : Palette.Ice, 2);
                    Dot(x + (i - 1.63f) * scale, y + 2.1f * scale - h, 0.14f * scale, Palette.Ink);
                }
            }
            else
            {
                for (int i = -1; i <= 1; i++)
                {
                    float dx = x + i * scale * 1.5f, dy = y + (i == 0 ? -0.6f : 0.5f) * scale;
                    Box(dx - scale * 0.54f, dy - scale * 0.81f, scale * 1.08f, scale * 1.72f, Palette.Demon, 0.5f * scale);
                    Dot(dx, dy - 0.7f * scale, 0.43f * scale, Palette.Gold);
                    Box(dx - 0.09f * scale, dy, 0.18f * scale, 0.8f * scale, Palette.Card);
                }
            }
        }
    }
}
