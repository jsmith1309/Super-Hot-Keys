using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SuperHotKey
{
    // Eye breaks (moved here from Desktop Clock): every few minutes every screen goes dark for a
    // few seconds with a countdown and a reminder to look into the distance. A notice at the top
    // of each screen warns shortly before. During a break the keyboard hook swallows every key,
    // so nothing typed reaches other apps. UI thread.
    internal static class EyeBreaks
    {
        private static readonly EyeBreakSchedule schedule = new EyeBreakSchedule();
        private static readonly Timer timer = new Timer();
        private static readonly List<BreakScreen> screens = new List<BreakScreen>();
        private static readonly List<BreakNotice> notices = new List<BreakNotice>();
        private static Config config;
        private static bool locked;

        // Read by the keyboard hook thread: swallow key presses while a break is on screen.
        public static volatile bool Blocking;

        static EyeBreaks()
        {
            timer.Interval = 1000;
            timer.Tick += delegate { Tick(); };
        }

        public static void Apply(Config c)
        {
            bool changed = config == null || c.BreaksEnabled != schedule.Enabled || c.BreakEveryMinutes != schedule.EveryMinutes;
            config = c;
            schedule.Enabled = c.BreaksEnabled;
            schedule.EveryMinutes = c.BreakEveryMinutes;
            schedule.LengthSeconds = c.BreakLengthSeconds;
            schedule.WarnSeconds = c.BreakWarnSeconds;
            if (changed) Handle(schedule.Reschedule(Now()));
            timer.Start();
        }

        public static bool Enabled
        {
            get { return config != null && config.BreaksEnabled; }
        }

        // "next at 16:40", "on a break", "paused while you're away", or "off".
        public static string Status()
        {
            if (!Enabled) return "off";
            if (schedule.State == BreakState.Break) return "on a break now";
            if (schedule.Away) return "you're away: the count starts when you're back";
            return "next at " + DateTime.Now.AddMilliseconds(schedule.NextAt - Now()).ToString("HH:mm");
        }

        public static void BreakNow()
        {
            Handle(schedule.StartNow(Now()));
        }

        public static void SessionLocked(bool isLocked)
        {
            locked = isLocked;
        }

        public static void Suspending()
        {
            Handle(schedule.Suspended());
        }

        public static void Stop()
        {
            timer.Stop();
            CloseNotices();
            CloseScreens();
        }

        private static long Now()
        {
            return DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
        }

        private static int IdleSeconds()
        {
            Native.LASTINPUTINFO li = new Native.LASTINPUTINFO();
            li.cbSize = (uint)Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
            if (!Native.GetLastInputInfo(ref li)) return 0;
            return (int)(unchecked((uint)Environment.TickCount - li.dwTime) / 1000);
        }

        private static void Tick()
        {
            if (config == null) return;
            Handle(schedule.Tick(Now(), IdleSeconds(), locked));
            if (schedule.State == BreakState.Break)
            {
                // Stay above everything, including windows that make themselves topmost later.
                foreach (BreakScreen s in screens) s.KeepOnTop();
            }
        }

        private static void Handle(BreakEvent e)
        {
            switch (e)
            {
                case BreakEvent.ShowWarning: ShowNotices(); break;
                case BreakEvent.CloseWarning: CloseNotices(); break;
                case BreakEvent.StartBreak: CloseNotices(); ShowScreens(); break;
                case BreakEvent.EndBreak: CloseScreens(); break;
            }
        }

        private static void ShowNotices()
        {
            CloseNotices();
            foreach (Screen s in Screen.AllScreens)
            {
                BreakNotice n = new BreakNotice(s.WorkingArea, schedule.NextAt, config.BreakAllowSkip);
                n.StartNow += delegate { BreakNow(); };
                n.Postpone += delegate { Handle(schedule.Postpone(Now())); };
                notices.Add(n);
                n.Show();
            }
        }

        private static void CloseNotices()
        {
            foreach (BreakNotice n in notices) { n.Close(); n.Dispose(); }
            notices.Clear();
        }

        private static void ShowScreens()
        {
            CloseScreens();
            Point cursor = Cursor.Position;
            BreakScreen main = null;
            foreach (Screen s in Screen.AllScreens)
            {
                BreakScreen b = new BreakScreen(s.Bounds, schedule.EndsAt, config.BreakLengthSeconds, config.BreakMessage, config.BreakAllowSkip);
                b.Skip += delegate { Handle(schedule.EndNow(Now())); };
                screens.Add(b);
                b.Show();
                if (s.Bounds.Contains(cursor)) main = b;
            }
            Blocking = true;
            Log.Trace(string.Format("eye break ({0} s)", config.BreakLengthSeconds));
            // The screen under the pointer takes the keyboard, away from the app in use.
            if (main != null)
            {
                Input.Mask();
                Native.SetForegroundWindow(main.Handle);
                main.Activate();
            }
        }

        private static void CloseScreens()
        {
            Blocking = false;
            foreach (BreakScreen b in screens) { b.AllowClose = true; b.Close(); b.Dispose(); }
            screens.Clear();
        }

        internal static long NowMs()
        {
            return Now();
        }
    }

    // The real screen scaling (1.5 on a 150% screen). Form.DeviceDpi says 96 in this app (.NET
    // only reports it when its own high-DPI mode is on), while fonts do scale; sizing by DeviceDpi
    // made the text big and the spacing small.
    internal static class Ui
    {
        private static float factor;

        public static float Factor
        {
            get
            {
                if (factor == 0)
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) factor = g.DpiX / 96f;
                }
                return factor;
            }
        }

        public static int Px(float cssPixels)
        {
            return (int)Math.Round(cssPixels * Factor);
        }
    }

    // One screen of the break, laid out like Desktop Clock's (its CSS sizes, in CSS pixels times
    // the screen scaling): a slowly breathing glow, "EYE BREAK", the countdown, the message, a
    // progress bar and, if allowed, Skip. Esc and Alt+F4 don't end it; only Skip does.
    internal sealed class BreakScreen : Form
    {
        public bool AllowClose;
        public event EventHandler Skip;
        private readonly long endsAt;
        private readonly int lengthSeconds;
        private readonly string message;
        private readonly bool allowSkip;
        private readonly Timer frame = new Timer();
        private readonly DateTime started = DateTime.UtcNow;
        private Rectangle skipRect;
        private bool skipHover;
        private static readonly Color Background = Color.FromArgb(0x0b, 0x0c, 0x10);

        public BreakScreen(Rectangle bounds, long endsAt, int lengthSeconds, string message, bool allowSkip)
        {
            this.endsAt = endsAt;
            this.lengthSeconds = lengthSeconds;
            this.message = message;
            this.allowSkip = allowSkip;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            BackColor = Background;
            Text = "Eye break";
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { e.Handled = true; e.SuppressKeyPress = true; };

            frame.Interval = 40;
            frame.Tick += delegate { Invalidate(); };
            frame.Start();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // TOOLWINDOW: not in Alt+Tab
                return cp;
            }
        }

        public void KeepOnTop()
        {
            if (IsHandleCreated)
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hover = allowSkip && skipRect.Contains(e.Location);
            if (hover != skipHover) { skipHover = hover; Cursor = hover ? Cursors.Hand : Cursors.Default; }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (allowSkip && skipRect.Contains(e.Location) && Skip != null) Skip(this, EventArgs.Empty);
            base.OnMouseClick(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose) e.Cancel = true; // Alt+F4 doesn't end a break
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            frame.Stop();
            frame.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float f = Ui.Factor;
            float cx = ClientSize.Width / 2f, cy = ClientSize.Height / 2f;
            double t = (DateTime.UtcNow - started).TotalSeconds;
            double fadeIn = Math.Min(1, t / 0.6);

            // Glow: a 520px circle, rgba(90,140,255,0.16) fading out; breathes over 8 s, growing
            // to 1.25x while fading to 0.6 (ease-in-out).
            double breath = (1 - Math.Cos(t * 2 * Math.PI / 8)) / 2;
            float r = 260 * f * (float)(1 + 0.25 * breath);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                using (PathGradientBrush glow = new PathGradientBrush(path))
                {
                    glow.CenterColor = Color.FromArgb((int)(255 * 0.16 * (1 - 0.4 * breath)), 90, 140, 255);
                    glow.SurroundColors = new[] { Color.FromArgb(0, 90, 140, 255) };
                    g.FillPath(glow, path);
                }
            }

            // The column, as in Desktop Clock: kicker 13px (line 1.4), gap 10, count 120px
            // (line 1), gap 10, message 18px (line 1.4, margins 4 / 18), gap 10, bar 3px,
            // then Skip (margin 28, 14px text, padding 6 x 18).
            float kickerH = 13 * 1.4f, countH = 120, msgH = 18 * 1.4f, skipH = 14 * 1.4f + 12;
            float total = kickerH + 10 + countH + 10 + 4 + msgH + 18 + 10 + 3 + (allowSkip ? 10 + 28 + skipH : 0);
            float y = cy - total * f / 2;
            int a = (int)(255 * fadeIn);

            using (Font kicker = new Font("Segoe UI Semibold", 13 * f, GraphicsUnit.Pixel))
            using (Brush kickerBrush = new SolidBrush(Color.FromArgb(a, 0x8d, 0x97, 0xa8)))
                DrawSpaced(g, "EYE BREAK", kicker, kickerBrush, cx, y + kickerH * f / 2, 0.14f * 13 * f);
            y += (kickerH + 10) * f;

            long left = Math.Max(0, endsAt - EyeBreaks.NowMs());
            int sec = (int)Math.Ceiling(left / 1000.0);
            string count = sec >= 60 ? string.Format("{0}:{1:00}", sec / 60, sec % 60) : sec.ToString();
            using (StringFormat center = new StringFormat(StringFormat.GenericTypographic))
            using (Font big = new Font("Segoe UI Light", 120 * f, GraphicsUnit.Pixel))
            using (Font msg = new Font("Segoe UI", 18 * f, GraphicsUnit.Pixel))
            using (Brush countBrush = new SolidBrush(Color.FromArgb(a, 0xf2, 0xf4, 0xf8)))
            using (Brush msgBrush = new SolidBrush(Color.FromArgb(a, 0xb8, 0xc0, 0xcc)))
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                // Centred on its 120px row. The font's own line is taller than the row, so the
                // box is the font's height (a box smaller than the line draws nothing at all).
                float lineH = big.GetHeight(g), rowMid = y + countH * f / 2;
                center.FormatFlags = (center.FormatFlags | StringFormatFlags.NoClip | StringFormatFlags.NoWrap) & ~StringFormatFlags.LineLimit;
                g.DrawString(count, big, countBrush, new RectangleF(0, rowMid - lineH / 2, ClientSize.Width, lineH), center);
                y += (countH + 10 + 4) * f;
                g.DrawString(message, msg, msgBrush, new RectangleF(cx - 320 * f, y, 640 * f, msgH * f), center);
                y += (msgH + 18 + 10) * f;
            }

            float bw = 280 * f, bh = Math.Max(2, 3 * f);
            using (Brush track = new SolidBrush(Color.FromArgb((int)(20 * fadeIn), 255, 255, 255)))
                FillRounded(g, track, new RectangleF(cx - bw / 2, y, bw, bh), bh / 2);
            double share = lengthSeconds > 0 ? Math.Min(1, left / (lengthSeconds * 1000.0)) : 0;
            if (share > 0)
            {
                using (Brush fill = new SolidBrush(Color.FromArgb(a, 0x6f, 0x9d, 0xff)))
                    FillRounded(g, fill, new RectangleF(cx - bw / 2, y, (float)(bw * share), bh), bh / 2);
            }
            y += (3 + 10 + 28) * f;

            if (allowSkip)
            {
                using (Font sf = new Font("Segoe UI", 14 * f, GraphicsUnit.Pixel))
                {
                    SizeF ts = g.MeasureString("Skip", sf, PointF.Empty, StringFormat.GenericTypographic);
                    float w = ts.Width + 36 * f, h = skipH * f;
                    RectangleF rf = new RectangleF(cx - w / 2, y, w, h);
                    skipRect = Rectangle.Round(rf);
                    Color border = skipHover ? Color.FromArgb(0x4a, 0x52, 0x62) : Color.FromArgb(0x2c, 0x31, 0x3c);
                    Color text = skipHover ? Color.FromArgb(0xdf, 0xe3, 0xea) : Color.FromArgb(0x8d, 0x97, 0xa8);
                    using (GraphicsPath p = Rounded(rf, 6 * f))
                    using (Pen pen = new Pen(Color.FromArgb(a, border), Math.Max(1, f)))
                        g.DrawPath(pen, p);
                    using (StringFormat c = new StringFormat(StringFormat.GenericTypographic))
                    using (Brush tb = new SolidBrush(Color.FromArgb(a, text)))
                    {
                        c.Alignment = StringAlignment.Center;
                        c.LineAlignment = StringAlignment.Center;
                        g.DrawString("Skip", sf, tb, rf, c);
                    }
                }
            }
        }

        // Text with letter-spacing (CSS letter-spacing: 0.14em), centred on cx.
        private static void DrawSpaced(Graphics g, string text, Font font, Brush brush, float cx, float cy, float spacing)
        {
            StringFormat tf = StringFormat.GenericTypographic;
            float[] widths = new float[text.Length];
            float total = 0;
            for (int i = 0; i < text.Length; i++)
            {
                widths[i] = text[i] == ' ' ? font.Size * 0.28f : g.MeasureString(text[i].ToString(), font, PointF.Empty, tf).Width;
                total += widths[i] + (i < text.Length - 1 ? spacing : 0);
            }
            float x = cx - total / 2;
            float top = cy - font.GetHeight(g) / 2;
            for (int i = 0; i < text.Length; i++)
            {
                g.DrawString(text[i].ToString(), font, brush, x, top, tf);
                x += widths[i] + spacing;
            }
        }

        private static void FillRounded(Graphics g, Brush b, RectangleF r, float radius)
        {
            if (r.Width < 2 * radius) { g.FillRectangle(b, r); return; }
            using (GraphicsPath p = Rounded(r, radius)) g.FillPath(b, p);
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // "Eye break in 10 s" at the top of a screen, with Start now (and Postpone 5 min when
    // skipping is allowed). Never takes the keyboard from what you're typing.
    internal sealed class BreakNotice : Form
    {
        public event EventHandler StartNow;
        public event EventHandler Postpone;
        private readonly long startsAt;
        private readonly Label text = new Label();
        private readonly Timer timer = new Timer();
        private readonly DateTime shown = DateTime.UtcNow;
        private static readonly Color Back = Color.FromArgb(0x16, 0x18, 0x1e);

        public BreakNotice(Rectangle workArea, long startsAt, bool allowPostpone)
        {
            this.startsAt = startsAt;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Back;
            Text = "Eye break soon";
            Font = new Font("Segoe UI", 10f);
            int w = Scale(allowPostpone ? 440 : 360), h = Scale(64);
            Bounds = new Rectangle(workArea.Left + (workArea.Width - w) / 2, workArea.Top + Scale(16), w, h);
            using (GraphicsPath p = Rounded(new Rectangle(0, 0, w, h), Scale(14))) Region = new Region(p);

            text.AutoSize = false;
            text.ForeColor = Color.FromArgb(0xe6, 0xe9, 0xef);
            text.TextAlign = ContentAlignment.MiddleLeft;
            text.SetBounds(Scale(32), 0, Scale(150), h);
            Controls.Add(text);

            int x = w - Scale(10);
            if (allowPostpone)
            {
                Button post = MakeButton("Postpone 5 min");
                x -= post.Width;
                post.Location = new Point(x, (h - post.Height) / 2);
                post.Click += delegate { if (Postpone != null) Postpone(this, EventArgs.Empty); };
                Controls.Add(post);
                x -= Scale(8);
            }
            Button now = MakeButton("Start now");
            x -= now.Width;
            now.Location = new Point(x, (h - now.Height) / 2);
            now.Click += delegate { if (StartNow != null) StartNow(this, EventArgs.Empty); };
            Controls.Add(now);

            timer.Interval = 250;
            timer.Tick += delegate { Update(); Invalidate(); };
            timer.Start();
            Update();
        }

        private int Scale(int v)
        {
            return Ui.Px(v);
        }

        private Button MakeButton(string caption)
        {
            Button b = new Button();
            b.Text = caption;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(0x3a, 0x41, 0x50);
            b.BackColor = Color.FromArgb(0x2a, 0x2f, 0x3a);
            b.ForeColor = Color.FromArgb(0xe6, 0xe9, 0xef);
            b.Font = new Font("Segoe UI", 9f);
            b.Padding = new Padding(4, 0, 4, 0);
            b.TabStop = false;
            b.Cursor = Cursors.Hand;
            // Sized to its text now, so the layout above can place it (AutoSize would only
            // apply after placing, pushing the last button past the edge).
            Size text = TextRenderer.MeasureText(caption, b.Font);
            b.Size = new Size(text.Width + Scale(22), text.Height + Scale(10));
            return b;
        }

        private new void Update()
        {
            long left = Math.Max(0, (long)Math.Ceiling((startsAt - EyeBreaks.NowMs()) / 1000.0));
            text.Text = string.Format("Eye break in {0} s", left);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08 | 0x08000000; // TOOLWINDOW | TOPMOST | NOACTIVATE
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Scale(14)))
            using (Pen border = new Pen(Color.FromArgb(0x34, 0x3a, 0x46)))
                g.DrawPath(border, p);
            // The pulsing dot.
            double t = (DateTime.UtcNow - shown).TotalSeconds;
            int alpha = (int)(255 * (0.65 + 0.35 * Math.Cos(t * 2 * Math.PI / 1.2)));
            int d = Scale(8);
            using (Brush dot = new SolidBrush(Color.FromArgb(alpha, 0x6f, 0x9d, 0xff)))
                g.FillEllipse(dot, Scale(16), (Height - d) / 2, d, d);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int dd = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, dd, dd, 180, 90);
            p.AddArc(r.Right - dd, r.Y, dd, dd, 270, 90);
            p.AddArc(r.Right - dd, r.Bottom - dd, dd, dd, 0, 90);
            p.AddArc(r.X, r.Bottom - dd, dd, dd, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
