using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DreamNet;
using C = DreamNet.Palette;
using Pos = DreamNet.Point;

namespace DreamOnlineWin
{
    internal sealed class WinCanvas : DuelCanvas, IDisposable
    {
        private readonly SolidBrush brush = new SolidBrush(Color.White);
        private readonly Pen pen = new Pen(Color.White);
        private readonly Dictionary<int, Font> fonts = new Dictionary<int, Font>();
        private readonly StringFormat format = new StringFormat(StringFormat.GenericTypographic);
        private Graphics graphics;
        public Func<bool, string, int, int, int, int, string> Edit;
        public float Scale = 1, OffsetX, OffsetY;

        public WinCanvas()
        {
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.LineAlignment = StringAlignment.Center;
            format.Trimming = StringTrimming.EllipsisCharacter;
            pen.StartCap = pen.EndCap = LineCap.Round;
        }

        public static Color Tint(int value) { return Color.FromArgb(unchecked((int)0xFF000000) | value); }

        public void Fit(int width, int height)
        {
            Scale = Math.Max(0.01f, Math.Min(width / (float)Width, height / (float)Height));
            OffsetX = (width - Width * Scale) / 2;
            OffsetY = (height - Height * Scale) / 2;
        }

        public void Pointer(int x, int y)
        {
            MouseX = (x - OffsetX) / Scale;
            MouseY = (y - OffsetY) / Scale;
        }

        public void Render(Graphics target, int width, int height, double time, DuelScreen screen)
        {
            graphics = target;
            Fit(width, height);
            Time = time;
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.Clear(Tint(C.Ink));
                graphics.TranslateTransform(OffsetX, OffsetY);
                graphics.ScaleTransform(Scale, Scale);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                screen.Draw(this, "退出");
            }
            finally
            {
                target.Restore(saved);
                graphics = null;
            }
        }

        public override void Box(float x, float y, float width, float height, int color, float radius = 0)
        {
            if (width <= 0 || height <= 0) return;
            brush.Color = Tint(color);
            float d = Math.Min(Math.Min(width, height), 2 * radius);
            if (d <= 1) graphics.FillRectangle(brush, x, y, width, height);
            else if (width == d && height == d) graphics.FillEllipse(brush, x, y, width, height);
            else
            {
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddArc(x, y, d, d, 180, 90);
                    path.AddArc(x + width - d, y, d, d, 270, 90);
                    path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
                    path.AddArc(x, y + height - d, d, d, 90, 90);
                    path.CloseFigure();
                    graphics.FillPath(brush, path);
                }
            }
        }

        public override void Text(string value, float x, float y, float width, float height, int size, int color, bool bold = false, int align = 0)
        {
            if (string.IsNullOrEmpty(value)) return;
            int key = 2 * size + (bold ? 1 : 0);
            Font font;
            if (!fonts.TryGetValue(key, out font))
            {
                font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                fonts.Add(key, font);
            }
            format.Alignment = (StringAlignment)align;
            brush.Color = Tint(color);
            graphics.DrawString(value, font, brush, new RectangleF(x, y, width, height), format);
        }

        public override string Field(bool isAddress, string value, int x, int y, int width, int height)
        {
            if (Edit != null) return Edit(isAddress, value, x, y, width, height);
            Text(value, x, y, width, height, 19, C.Paper);
            return value;
        }

        private void Line(float x1, float y1, float x2, float y2, int color, float stroke)
        {
            pen.Width = stroke;
            pen.Color = Tint(color);
            graphics.DrawLine(pen, x1, y1, x2, y2);
        }

        private void Ring(float x, float y, float radius, int color, float stroke, bool dotted = false)
        {
            pen.Width = stroke;
            pen.Color = Tint(color);
            pen.DashStyle = dotted ? DashStyle.Dash : DashStyle.Solid;
            graphics.DrawEllipse(pen, x - radius, y - radius, 2 * radius, 2 * radius);
            pen.DashStyle = DashStyle.Solid;
        }

        public override void Stage(Match match, int localId, bool duo)
        {
            Box(21, 65, 926, 630, C.Ink);
            Box(24, 69, 920, 622, C.Edge, 17);
            Box(24, 66, 920, 619, C.Slate, 17);
            Box(34, 77, 900, 606, C.Coal, 11);
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? 31 : 934;
                Box(x - 2, 115, 5, 121, i == 0 ? C.Angel : C.Demon, 2);
                Box(x - 2, 524, 5, 121, i == 0 ? C.Angel : C.Demon, 2);
            }
            if (match.Map == Arena.Tiles) DrawTiles(match);
            else
            {
                Box(Left, Top, Right - Left, Bottom - Top, C.Ground, 6);
                for (int i = 1; i < Board.Width; i++) Line(X(i), Top, X(i), Bottom, 0xAAC0D3, 1);
                for (int i = 1; i < Board.Depth; i++) Line(Left, Y(i), Right, Y(i), 0xAAC0D3, 1);
                if (match.Map == Arena.Domino) DrawDomino(match);
                else DrawSwarm(match);
            }
            GraphicsState clip = graphics.Save();
            graphics.SetClip(new RectangleF(Left, Top, Right - Left, Bottom - Top));
            foreach (Runner p in match.Players)
            {
                if (p == null) continue;
                int color = C.Team(p.Team);
                float px = X(p.X), py = Y(p.Z);
                if (p.Pulse > 0)
                {
                    float range = match.Map == Arena.Swarm ? Board.BugReach : match.Map == Arena.Tiles ? 2.7f : 0.95f;
                    float progress = 1 - p.Pulse / (float)Match.PulseTicks;
                    Ring(X(p.CastX), Y(p.CastZ), Unit * range * (0.25f + 0.75f * progress), color, 6 - progress * 5);
                }
                if (p.Id != localId && !duo) continue;
                if (match.Map == Arena.Swarm)
                {
                    Ring(px, py, Board.BugReach * Unit, C.Edge, 3, true);
                    Ring(px, py, Board.BugReach * Unit, color, 2, true);
                }
                if (match.Map == Arena.Domino && match.Wave == 0 && p.Cooldown == 0)
                {
                    int target = match.FindCard(p);
                    if (target >= 0)
                    {
                        Pos point = Board.Slot(target);
                        Ring(X(point.X), Y(point.Z) - 6, 29, C.Ink, 5);
                        Ring(X(point.X), Y(point.Z) - 6, 29, color, 3);
                    }
                }
            }
            graphics.Restore(clip);
            foreach (Runner p in match.Players)
            {
                if (p == null) continue;
                float x = X(p.X), y = Y(p.Z);
                Box(x - 23, y - 6, 46, 23, C.Ink, 11);
                Box(x - 20, y - 6, 40, 19, C.Team(p.Team), 9);
                float bounce = (float)Math.Sin(Time * 3 + p.Id) * 1.4f;
                Avatar(x, y - 9 + bounce, 19, p.Team);
                if (p.Id == localId || duo)
                {
                    Line(x - 6, y + 21, x, y + 25, C.Ink, 6);
                    Line(x + 6, y + 21, x, y + 25, C.Ink, 6);
                    Line(x - 6, y + 21, x, y + 25, C.Gold, 3);
                    Line(x + 6, y + 21, x, y + 25, C.Gold, 3);
                }
            }
        }

        private void DrawTiles(Match m)
        {
            for (int i = 0; i < m.Tiles.Length; i++)
            {
                Pos tile = Board.Tile(i);
                float x = X(tile.X) - Unit + 2, y = Y(tile.Z) - Unit + 2;
                bool white = m.Tiles[i] == Side.Angel;
                int color = white ? C.Ice : 0x111B2B;
                foreach (Runner p in m.Players)
                {
                    if (p == null || p.Pulse == 0 || p.Team != m.Tiles[i]) continue;
                    if (Board.InStamp(p.Team, Board.Cell(p.CastX, p.CastZ), i))
                        color = C.Mix(color, C.Team(p.Team), 0.8f * p.Pulse / Match.PulseTicks);
                }
                Box(x, y + 2, 70, 69, white ? 0x93A8BD : 0x050C19, 7);
                Box(x, y, 70, 67, color, 7);
                Box(x + 7, y + 5, 56, 2, white ? 0xFFFFFF : C.Raised, 1);
            }
        }

        private void DrawDomino(Match m)
        {
            float endX = X(Board.Finish.X), sy = Y(Board.Start.Z), startX = X(Board.Start.X);
            for (int lane = 0; lane < Board.Lanes; lane++)
            {
                float x = startX, y = sy;
                for (int step = 0; step < Board.Length; step++)
                {
                    Pos point = Board.Slot(lane * Board.Length + step);
                    Line(x, y, X(point.X), Y(point.Z), 0x829CB5, 7);
                    x = X(point.X); y = Y(point.Z);
                }
                Line(x, y, endX, sy, 0x829CB5, 7);
            }
            GraphicsState track = graphics.Save();
            graphics.SetClip(new RectangleF(Left, Top, Right - Left, Bottom - Top));
            Ring(startX, sy, Board.StartReach * Unit, C.Slate, 2, true);
            graphics.Restore(track);
            Dot(startX, sy, 32, C.Coal);
            Dot(startX, sy - 7, 29, C.Angel);
            Dot(endX, sy, 34, C.Coal);
            if (m.Winner == Side.Angel) Box(endX - 12, sy - 21, 57, 37, C.Gold, 6);
            else
            {
                Box(endX - 18, sy - 43, 36, 64, 0xB77A35, 6);
                Box(endX - 18, sy - 50, 36, 61, C.Gold, 6);
            }
            for (int i = 0; i < m.Cards.Length; i++)
            {
                Pos slot = Board.Slot(i);
                float x = X(slot.X), y = Y(slot.Z);
                Card card = m.Cards[i];
                if (card.Kind == CardKind.Planned)
                {
                    Dot(x, y, 9, C.Slate);
                    Dot(x, y, 5, C.Ground);
                }
                else if (card.Kind == CardKind.Gap)
                {
                    Ring(x, y, 20, 0x934454, 2.5f, true);
                    Box(x - 5, y - 5, 10, 10, 0x934454, 3);
                }
                else
                {
                    int fill = card.Kind == CardKind.Normal ? C.Paper : C.Gold;
                    if (card.Down)
                    {
                        Box(x - 12, y - 10, 53, 26, C.Slate, 4);
                        Box(x - 12, y - 14, 52, 25, fill, 4);
                        Dot(x + 25, y - 1, 3, C.Coal);
                        continue;
                    }
                    Box(x - 12, y - 12, 33, 28, 0x8196AB, 5);
                    Box(x - 15, y - 33, 30, 43, C.Coal, 5);
                    Box(x - 13, y - 35, 24, 40, fill, 4);
                    Box(x - 11, y - 16, 20, 1.6f, C.Slate);
                    Dot(x - 1, y - 25, 3.7f, C.Coal);
                    Dot(x - 6, y - 5, 2.9f, C.Coal);
                    Dot(x + 4, y - 5, 2.9f, C.Coal);
                    if (card.Shield > 0)
                    {
                        Ring(x, y - 11, 26, C.Gold, 3);
                        Box(x - 13, y + 21, 26 * card.Shield / (10f * Match.Rate), 4, C.Gold, 2);
                    }
                }
            }
            if (m.Dealt < Board.CardCount)
            {
                Pos slot = Board.Slot(m.NextCard);
                float x = X(slot.X), y = Y(slot.Z) - 40;
                Dot(x, y, 18, C.Ink);
                Dot(x, y, 15, C.Purple);
                Dot(x - 5, y, 2, C.Coal);
                Dot(x + 5, y, 2, C.Coal);
                Dot(x + 6, y - 16, 6, C.Gold);
            }
        }

        private void DrawSwarm(Match m)
        {
            for (int i = 0; i < Board.Nests.Length; i++)
            {
                Pos nest = Board.Nests[i];
                float x = X(nest.X), y = Y(nest.Z);
                bool next = m.Spawned < Board.Quota && i == m.Spawned % Board.Nests.Length;
                Dot(x, y, 36, C.Slate);
                Dot(x, y, 31, next ? C.Gold : 0x8CA4BB);
                Dot(x, y, 24, C.Coal);
                for (int k = -1; k <= 1; k++) Line(x + 9 * k, y - 17, x + 9 * k, y + 17, C.Slate, 3);
                if (next) Ring(x, y, 37 + 8 * (float)Math.Abs(Math.Sin(Time * 2)), 0xB37B34, 2);
            }
            foreach (Block block in Board.Blocks)
            {
                float w = block.Width * Unit, h = block.Depth * Unit;
                float x = X(block.X) - w / 2, y = Y(block.Z) - h / 2;
                Box(x + 5, y + 6, w, h, 0x8198AF, 7);
                Box(x, y - 12, w, h + 12, C.Slate, 7);
                Box(x, y - 14, w, h, C.Ice, 7);
                Box(x + 7, y - 9, w - 14, 3, 0xFFFFFF, 1);
                Dot(x + w / 2, y + h / 2 - 12, 4, 0x9BAEC0);
            }
            foreach (Bug b in m.Bugs)
            {
                float x = X(b.X), y = Y(b.Z);
                GraphicsState saved = graphics.Save();
                graphics.TranslateTransform(x, y);
                graphics.RotateTransform(b.Id * 63 + 7 * (float)Math.Sin(5 * Time + b.Id));
                float scuttle = (float)Math.Sin(Time * 19 + b.Id) * 2;
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    for (int k = -1; k <= 1; k++)
                        Line(dir * 4, 5 * k, dir * 14, k * 9 + scuttle * dir, C.Ink, 2.5f);
                    Line(dir * 3, -7, dir * 10, -17, C.Ink, 2);
                }
                Box(-9, -12, 18, 26, C.Ink, 9);
                Box(-7, -5, 14, 17, 0xB9594A, 7);
                Line(0, -2, 0, 11, C.Ink, 1.6f);
                Dot(-3, -8, 1.9f, C.Gold);
                Dot(3, -8, 1.9f, C.Gold);
                graphics.Restore(saved);
            }
        }

        public void Dispose()
        {
            foreach (Font font in fonts.Values) font.Dispose();
            format.Dispose();
            brush.Dispose();
            pen.Dispose();
        }
    }
}
