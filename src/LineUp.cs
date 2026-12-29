using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SuperHotKey
{
    // "Line up the monitors": a line across each of two monitors. Moved until they're one straight line,
    // they tell how high the monitors stand, which Windows can't know. UI thread.
    internal static class LineUp
    {
        private static LineUpScreen still, moving;
        private static PointerMap map;
        private static List<Display> all;
        private static Action<string, double> save;
        private static int index;

        // save(name, level) for each monitor but the first.
        public static void Show(Config c, Action<string, double> saveLevel)
        {
            Close();
            save = saveLevel;
            map = Crossing.Look(c);
            using (new DpiScope()) all = Displays.All();
            if (map == null || all.Count < 2 || map.Screens.Length != all.Count) { TrayApp.Notify(WindowTools.OneMonitor); return; }
            index = 1;
            ShowPair();
        }

        internal static LineUpScreen Moving { get { return moving; } }
        internal static LineUpScreen Still { get { return still; } }

        private static void ShowPair()
        {
            Display a = all[index - 1], b = all[index];
            int middle = (a.Bounds.Top + a.Bounds.Bottom) / 2;
            using (new DpiScope())
            {
                still = new LineUpScreen(a, middle, false, "This line stays here.\nMove the one on " + b.Name + ".");
                moving = new LineUpScreen(b, map.LevelWith(index - 1, middle, index), true,
                    "Make the two lines one straight line across both monitors.\nDrag this line, or use the wheel or the \u2191 \u2193 keys (with Shift: faster).");
                foreach (LineUpScreen s in new[] { still, moving })
                {
                    s.Saved += delegate { Next(); };
                    s.Cancelled += delegate { Close(); };
                    s.Moved += delegate(int by) { if (moving != null) moving.Shift(by); };
                    s.ShowPlaced();
                }
            }
            Input.Mask();
            Native.SetForegroundWindow(moving.Handle);
            moving.Activate();
        }

        private static void Next()
        {
            if (moving == null) return;
            string name = all[index].Name;
            double level = map.LevelOf(index - 1, still.Line, index, moving.Line);
            bool more = index + 1 < all.Count;
            Action<string, double> done = save;
            // The next one is compared with this one, where it is now.
            PointerMap.Screen s = map.Screens[index];
            s.Top = -level - s.Tall / 2;
            map.Screens[index] = s;
            Close();
            done(name, level);
            if (!more) return;
            index++;
            ShowPair();
        }

        public static void Close()
        {
            LineUpScreen a = still, b = moving;
            still = moving = null;
            if (a != null) { a.Close(); a.Dispose(); }
            if (b != null) { b.Close(); b.Dispose(); }
        }
    }

    internal sealed class LineUpScreen : Form
    {
        public event Action Saved, Cancelled;
        public event Action<int> Moved;
        public int Line;                        // where the line is, in desktop pixels

        private readonly Native.RECT place;
        private readonly bool moves;
        private readonly string text;
        private readonly float scale;
        private readonly Button ok, cancel;
        private bool closing;

        public LineUpScreen(Display d, int line, bool moves, string text)
        {
            place = d.Bounds;
            scale = d.Scale;
            Line = line;
            this.moves = moves;
            this.text = text;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(place.Left, place.Top, d.Width, d.Height);
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(0x16, 0x18, 0x1d);
            Text = "Line up the monitors";
            if (!moves) return;
            ok = AddButton("Save", delegate { Raise(Saved); });
            cancel = AddButton("Cancel", delegate { Raise(Cancelled); });
            PlaceButtons();
        }

        private Button AddButton(string label, EventHandler click)
        {
            Button b = new Button();
            b.Text = label;
            b.Font = new Font("Segoe UI", 15 * scale, GraphicsUnit.Pixel);
            b.Size = new Size((int)(110 * scale), (int)(36 * scale));
            b.FlatStyle = FlatStyle.Flat;
            b.ForeColor = Color.White;
            b.BackColor = Color.FromArgb(0x2d, 0x31, 0x3a);
            b.TabStop = false;
            b.Click += click;
            Controls.Add(b);
            return b;
        }

        // The text and the buttons keep to the half the line isn't in.
        private int TextTop
        {
            get { return Line - place.Top > ClientSize.Height / 2 ? ClientSize.Height / 6 : ClientSize.Height * 2 / 3; }
        }

        private void PlaceButtons()
        {
            if (ok == null) return;
            int y = TextTop + (int)(110 * scale), gap = (int)(12 * scale);
            ok.Location = new Point(ClientSize.Width / 2 - ok.Width - gap / 2, y);
            cancel.Location = new Point(ClientSize.Width / 2 + gap / 2, y);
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

        // Call inside a DpiScope.
        public void ShowPlaced()
        {
            Show();
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, place.Left, place.Top, place.Right - place.Left, place.Bottom - place.Top, 0);
            PlaceButtons();
        }

        public void Shift(int by)
        {
            Line = Math.Max(place.Top, Math.Min(place.Bottom - 1, Line + by));
            PlaceButtons();
            Invalidate();
        }

        private static void Raise(Action a)
        {
            if (a != null) a();
        }

        // Before the buttons get the key: arrows would move between them.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int step = (keyData & Keys.Shift) != 0 ? 10 : 1;
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: if (Moved != null) Moved(-step); return true;
                case Keys.Down: if (Moved != null) Moved(step); return true;
                case Keys.Enter: BeginInvoke((Action)delegate { Raise(Saved); }); return true;
                case Keys.Escape: BeginInvoke((Action)delegate { Raise(Cancelled); }); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Moved != null) Moved(-Math.Sign(e.Delta) * 5);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (moves && e.Button == MouseButtons.Left) Shift(place.Top + e.Y - Line);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (moves && e.Button == MouseButtons.Left) Shift(place.Top + e.Y - Line);
        }

        // Switched to another program: don't stay in front of it.
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (closing || !IsHandleCreated) return;
            BeginInvoke((Action)delegate { if (!closing && ActiveForm == null) Raise(Cancelled); });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (e.CloseReason == CloseReason.UserClosing && LineUp.Moving != null) Raise(Cancelled); // Alt+F4
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int y = Line - place.Top, thick = Math.Max(2, (int)Math.Round(2 * scale));
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0xF5, 0x9E, 0x0B)))
                g.FillRectangle(b, 0, y - thick / 2, ClientSize.Width, thick);
            float margin = 24 * scale;
            using (Font f = new Font("Segoe UI", 18 * scale, GraphicsUnit.Pixel))
            using (StringFormat centre = new StringFormat())
            {
                centre.Alignment = StringAlignment.Center;
                g.DrawString(text, f, Brushes.White, new RectangleF(margin, TextTop, ClientSize.Width - 2 * margin, 105 * scale), centre);
            }
        }
    }
}
