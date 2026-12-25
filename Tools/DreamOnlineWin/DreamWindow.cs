using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DreamNet;
using Pad = DreamNet.Controls;

namespace DreamOnlineWin
{
    internal sealed class DreamWindow : Form
    {
        private readonly PlaySession play = new PlaySession(text => Trace.WriteLine(text));
        private readonly DuelScreen screen;
        private readonly WinCanvas canvas = new WinCanvas();
        private readonly Timer timer = new Timer { Interval = 15 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly HashSet<Keys> held = new HashSet<Keys>();
        private readonly HashSet<Keys> pressed = new HashSet<Keys>();
        private readonly TextBox nickname, address;
        private double previous;
        private Font fieldFont;
        private bool closed;

        public DreamWindow()
        {
            Text = "梦境对决  ·  Dream Online";
            screen = new DuelScreen(play, Close);
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = WinCanvas.Tint(Palette.Ink);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(740, 450);
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            float factor = Math.Min(1, Math.Min((work.Width - 48) / 1280f, (work.Height - 76) / 720f));
            ClientSize = new Size((int)(1280 * factor), (int)(720 * factor));
            nickname = MakeField(screen.Name, 10);
            address = MakeField(screen.Address, 15);
            canvas.Edit = LayoutField;
            timer.Tick += TickGame;
            ResizeRedraw = true;
        }

        private TextBox MakeField(string start, int limit)
        {
            var field = new TextBox
            {
                MaxLength = limit, Text = start, BorderStyle = BorderStyle.None,
                BackColor = BackColor, ForeColor = WinCanvas.Tint(Palette.Paper), Visible = false
            };
            Controls.Add(field);
            return field;
        }

        private string LayoutField(bool ip, string value, int x, int y, int width, int height)
        {
            TextBox field = ip ? address : nickname;
            float fontSize = Math.Max(11, (float)Math.Round(19 * canvas.Scale));
            if (fieldFont == null || Math.Abs(fieldFont.Size - fontSize) > 0.1)
            {
                Font old = fieldFont;
                fieldFont = new Font("Microsoft YaHei UI", fontSize, GraphicsUnit.Pixel);
                nickname.Font = address.Font = fieldFont;
                if (old != null) old.Dispose();
            }
            int left = (int)Math.Round(canvas.OffsetX + x * canvas.Scale);
            int top = (int)Math.Round(canvas.OffsetY + (y + height * 0.5f) * canvas.Scale - field.Height * 0.5f);
            field.SetBounds(left, top, (int)(width * canvas.Scale), field.Height);
            field.Visible = true;
            return field.Text;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            previous = clock.Elapsed.TotalSeconds;
            timer.Start();
        }

        private void TickGame(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            Pad first = new Pad(), second = new Pad();
            if (screen.InGame && !screen.Confirming && ContainsFocus)
            {
                first = new Pad(Axis(Keys.D, Keys.A) + (play.Duo ? 0 : Axis(Keys.Right, Keys.Left)),
                    Axis(Keys.W, Keys.S) + (play.Duo ? 0 : Axis(Keys.Up, Keys.Down)), pressed.Contains(Keys.E), pressed.Contains(Keys.Space));
                if (play.Duo)
                    second = new Pad(Axis(Keys.Right, Keys.Left), Axis(Keys.Up, Keys.Down),
                        pressed.Contains(Keys.ShiftKey) || pressed.Contains(Keys.LShiftKey) || pressed.Contains(Keys.RShiftKey), pressed.Contains(Keys.Enter));
            }
            pressed.Clear();
            play.Pump(now - previous, first, second);
            previous = now;
            if (!screen.OnHome && (nickname.Visible || address.Visible))
            {
                nickname.Visible = address.Visible = false;
                ActiveControl = null;
                Focus();
            }
            if (WindowState != FormWindowState.Minimized) Invalidate();
        }

        private int Axis(Keys positive, Keys negative)
        {
            return (held.Contains(positive) ? 1 : 0) - (held.Contains(negative) ? 1 : 0);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Escape || (screen != null && screen.InGame)) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (held.Add(Keys.Escape)) screen.Escape();
                e.Handled = true;
            }
            else if (screen.InGame && !screen.Confirming)
            {
                if (held.Add(e.KeyCode)) pressed.Add(e.KeyCode);
                e.Handled = true;
            }
            if (!closed) base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            held.Remove(e.KeyCode);
            base.OnKeyUp(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            held.Clear();
            pressed.Clear();
            base.OnDeactivate(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            canvas.Pointer(e.X, e.Y);
            Cursor = screen.HasAction(canvas.MouseX, canvas.MouseY) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            canvas.Pointer(e.X, e.Y);
            if (screen.OnHome) { screen.Name = nickname.Text; screen.Address = address.Text; }
            ActiveControl = null;
            screen.Click(canvas.MouseX, canvas.MouseY);
            if (closed) return;
            held.Clear();
            pressed.Clear();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!closed) canvas.Render(e.Graphics, ClientSize.Width, ClientSize.Height, clock.Elapsed.TotalSeconds, screen);
            base.OnPaint(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !closed)
            {
                closed = true;
                timer.Dispose();
                play.Dispose();
                canvas.Dispose();
                if (fieldFont != null) fieldFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var window = new DreamWindow()) Application.Run(window);
        }
    }
}
