using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace SuperHotKey
{
    // The text changes offered by the case menu. Pure functions.
    internal static class TextTools
    {
        public static string Upper(string s) { return CultureInfo.CurrentCulture.TextInfo.ToUpper(s); }

        public static string Lower(string s) { return CultureInfo.CurrentCulture.TextInfo.ToLower(s); }

        public static string Title(string s)
        {
            TextInfo ti = CultureInfo.CurrentCulture.TextInfo;
            // Windows only knows the straight apostrophe as part of a word: with a curly one,
            // "it\u2019s" would become "It\u2019S".
            char[] c = ti.ToTitleCase(Lower(s).Replace('\u2019', '\'')).ToCharArray();
            for (int i = 0; i < c.Length; i++)
            {
                if (s[i] == '\u2019') c[i] = s[i];
            }
            return ordinal.Replace(new string(c), delegate(Match m) { return Lower(m.Value); });
        }

        private static readonly Regex ordinal = new Regex(@"\b\d+(?:St|Nd|Rd|Th)\b"); // 3Rd -> 3rd

        // The first letter of the text, of each paragraph, and after . ! or ? (also when a quote
        // or bracket comes in between).
        private static readonly Regex sentenceStart = new Regex(
            "(?:^|[.!?][\"'\u201D\u2019)\\]]*\\s+|\n[ \t]*\r?\n)[\\s\"'\u201C\u2018\u00AB\u00BF\u00A1(\\[]*\\p{Ll}");
        private static readonly Regex englishI = new Regex(@"\bi\b(?!\.e\b)");

        public static string Sentence(string s)
        {
            string t = sentenceStart.Replace(Lower(s), delegate(Match m) { return Upper(m.Value); });
            // "i" and "i'm" on their own are only always capitals in English.
            return CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "en" ? englishI.Replace(t, "I") : t;
        }

        private static readonly Regex anyLineBreak = new Regex("\r\n|[\n\v\f\r\u0085\u2028\u2029]");

        // Makes every line break a Windows line break (CR LF).
        public static string FixLinebreaks(string s)
        {
            return anyLineBreak.Replace(s, "\r\n");
        }

        private static readonly Regex lineBreak = new Regex("\r\n|[\n\v\f\r\u0085\u2028\u2029]");
        private static readonly Regex blankLine = new Regex(@"^[ \t]*$");

        private static string[] Lines(string s)
        {
            return lineBreak.Split(s);
        }

        // Each line without spaces at its ends, and no blank lines at the start or end.
        public static string Trimmed(string s)
        {
            string[] lines = Lines(s);
            for (int i = 0; i < lines.Length; i++) lines[i] = lines[i].Trim();
            return string.Join("\r\n", lines).Trim();
        }

        // Everything on one line, single spaces.
        public static string OneLine(string s)
        {
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        // Joins lines that were broken in the middle of a paragraph (as text copied from a PDF
        // or an email often is), but keeps the blank lines between paragraphs.
        public static string RemoveHardReturns(string s)
        {
            List<string> paragraphs = new List<string>();
            List<string> current = new List<string>();
            foreach (string line in Lines(s))
            {
                if (line.Trim().Length == 0)
                {
                    if (current.Count > 0) { paragraphs.Add(string.Join(" ", current.ToArray())); current.Clear(); }
                    continue;
                }
                current.Add(line.Trim());
            }
            if (current.Count > 0) paragraphs.Add(string.Join(" ", current.ToArray()));
            return string.Join("\r\n\r\n", paragraphs.ToArray());
        }

        public static string RemoveBlankLines(string s)
        {
            List<string> kept = new List<string>();
            foreach (string line in Lines(s))
            {
                if (!blankLine.IsMatch(line)) kept.Add(line);
            }
            return string.Join("\r\n", kept.ToArray());
        }

        // "• " before each non-blank line (existing bullets or numbers are replaced).
        public static string BulletList(string s)
        {
            return Listed(s, false);
        }

        public static string NumberedList(string s)
        {
            return Listed(s, true);
        }

        private static readonly Regex existingMarker = new Regex(@"^\s*(?:[-*\u2022\u25E6\u2023]|\d+[.)])\s+");

        private static string Listed(string s, bool numbered)
        {
            List<string> result = new List<string>();
            int n = 0;
            foreach (string line in Lines(s))
            {
                string t = existingMarker.Replace(line, "").Trim();
                if (t.Length == 0) continue;
                n++;
                result.Add((numbered ? n + ". " : "\u2022 ") + t);
            }
            return string.Join("\r\n", result.ToArray());
        }

        // The paste-menu options, in the order they are applied: clean-up, then case, then list.
        // Within "case" and within "list" only one option can be chosen.
        public static readonly string[] PasteOptions =
        {
            "trim", "oneline", "hardreturns", "blanklines",
            "upper", "lower", "title", "sentence",
            "bullets", "numbers"
        };

        public static string ApplyPasteOptions(string text, ICollection<string> options)
        {
            string s = text;
            foreach (string o in PasteOptions)
            {
                if (!options.Contains(o)) continue;
                switch (o)
                {
                    case "trim": s = Trimmed(s); break;
                    case "oneline": s = OneLine(s); break;
                    case "hardreturns": s = RemoveHardReturns(s); break;
                    case "blanklines": s = RemoveBlankLines(s); break;
                    case "upper": s = Upper(s); break;
                    case "lower": s = Lower(s); break;
                    case "title": s = Title(s); break;
                    case "sentence": s = Sentence(s); break;
                    case "bullets": s = BulletList(s); break;
                    case "numbers": s = NumberedList(s); break;
                }
            }
            return s;
        }

        // Reverses the text, keeping CR LF pairs, surrogate pairs and combining accents together.
        public static string Reverse(string s)
        {
            List<string> parts = new List<string>();
            TextElementEnumerator e = StringInfo.GetTextElementEnumerator(s);
            while (e.MoveNext())
            {
                string el = e.GetTextElement();
                if (el == "\n" && parts.Count > 0 && parts[parts.Count - 1] == "\r") parts[parts.Count - 1] = "\r\n";
                else parts.Add(el);
            }
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = parts.Count - 1; i >= 0; i--) sb.Append(parts[i]);
            return sb.ToString();
        }
    }

    // Caps+Shift+V: paste the clipboard text with any mix of changes. Tick options (click, or
    // press their letter: the menu stays open), then choose Paste (or press P / Enter on it).
    // The ticks are remembered for next time. The clipboard itself is left as it was.
    internal static class PasteMenu
    {
        private static ContextMenuStrip menu;
        private static ToolStripMenuItem preview;
        private static readonly Dictionary<string, ToolStripMenuItem> boxes = new Dictionary<string, ToolStripMenuItem>();
        private static readonly string[][] groups = { new[] { "upper", "lower", "title", "sentence" }, new[] { "bullets", "numbers" } };
        private static string pendingText;
        private static IntPtr targetWindow;
        private static bool keepOpen;

        public static void Show(IHost host)
        {
            string text = ClipTools.GetText();
            if (string.IsNullOrEmpty(text))
            {
                TrayApp.Notify("The clipboard has no text");
                return;
            }
            targetWindow = Native.GetForegroundWindow();
            pendingText = text;
            if (menu == null) menu = Build();
            UpdatePreview();
            host.ShowPopup(menu);
        }

        private static ContextMenuStrip Build()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            preview = new ToolStripMenuItem("");
            preview.Enabled = false;
            m.Items.Add(preview);
            m.Items.Add(new ToolStripSeparator());
            Box(m, "trim", "&Trimmed");
            Box(m, "oneline", "&One line");
            Box(m, "hardreturns", "Remove &hard returns");
            Box(m, "blanklines", "Remove &blank lines");
            m.Items.Add(new ToolStripSeparator());
            Box(m, "upper", "&UPPERCASE");
            Box(m, "lower", "&lowercase");
            Box(m, "title", "Title &Case");
            Box(m, "sentence", "&Sentence case");
            m.Items.Add(new ToolStripSeparator());
            Box(m, "bullets", "Bullet l&ist");
            Box(m, "numbers", "&Numbered list");
            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem paste = new ToolStripMenuItem("&Paste");
            paste.Font = new System.Drawing.Font(paste.Font, System.Drawing.FontStyle.Bold);
            paste.Click += delegate { DoPaste(m); };
            m.Items.Add(paste);
            ToolStripMenuItem clear = new ToolStripMenuItem("Clear ticks");
            clear.Click += delegate { foreach (ToolStripMenuItem b in boxes.Values) b.Checked = false; };
            m.Items.Add(clear);

            // Clicking a tick box (or "Clear ticks") keeps the menu open.
            m.ItemClicked += delegate(object sender, ToolStripItemClickedEventArgs e)
            {
                keepOpen = e.ClickedItem != paste;
            };
            m.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && keepOpen) e.Cancel = true;
                keepOpen = false;
            };
            return m;
        }

        private static void Box(ContextMenuStrip m, string option, string text)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.CheckOnClick = true;
            item.CheckedChanged += delegate
            {
                // Only one case and one list style at a time.
                if (item.Checked)
                {
                    foreach (string[] g in groups)
                    {
                        if (Array.IndexOf(g, option) < 0) continue;
                        foreach (string other in g)
                        {
                            if (other != option) boxes[other].Checked = false;
                        }
                    }
                }
                UpdatePreview();
            };
            boxes[option] = item;
            m.Items.Add(item);
        }

        private static List<string> Chosen()
        {
            List<string> chosen = new List<string>();
            foreach (KeyValuePair<string, ToolStripMenuItem> kv in boxes)
            {
                if (kv.Value.Checked) chosen.Add(kv.Key);
            }
            return chosen;
        }

        // The first line of the result, so you can see what Paste will give.
        private static void UpdatePreview()
        {
            if (preview == null || pendingText == null) return;
            string result = TextTools.ApplyPasteOptions(pendingText, Chosen());
            string first = result.Replace("\r\n", " \u21B5 ").Replace("\n", " \u21B5 ");
            if (first.Length > 60) first = first.Substring(0, 59) + "\u2026";
            preview.Text = (Chosen().Count == 0 ? "Plain text: " : "Result: ") + first.Replace("&", "&&");
        }

        private static void DoPaste(ContextMenuStrip m)
        {
            string source = pendingText;
            IntPtr target = targetWindow;
            pendingText = null;
            if (source == null) return;
            string result = TextTools.ApplyPasteOptions(source, Chosen());
            m.BeginInvoke((Action)delegate
            {
                Native.SetForegroundWindow(target);
                Thread.Sleep(50);
                ClipTools.PasteText(result);
            });
        }
    }

    // Caps+C: copies the colour of the pixel under the pointer, e.g. #2563EB.
    internal static class ColorPicker
    {
        public static void Pick(string format)
        {
            int r, g, b;
            using (new DpiScope())
            {
                Native.POINT p;
                Native.GetCursorPos(out p);
                IntPtr dc = Native.GetDC(IntPtr.Zero);
                uint c = Native.GetPixel(dc, p.X, p.Y);
                Native.ReleaseDC(IntPtr.Zero, dc);
                if (c == 0xFFFFFFFF) return; // CLR_INVALID
                r = (int)(c & 0xFF);
                g = (int)((c >> 8) & 0xFF);
                b = (int)((c >> 16) & 0xFF);
            }
            string text = Format(r, g, b, format);
            try { Clipboard.SetText(text); }
            catch (System.Runtime.InteropServices.ExternalException) { TrayApp.Notify(ClipTools.Busy); return; }
            TrayApp.Notify(text + " copied", System.Drawing.Color.FromArgb(r, g, b));
        }

        public static string Format(int r, int g, int b, string format)
        {
            if (string.Equals(format, "rgb", StringComparison.OrdinalIgnoreCase)) return string.Format("rgb({0}, {1}, {2})", r, g, b);
            return string.Format("#{0:X2}{1:X2}{2:X2}", r, g, b);
        }
    }

    // Clipboard helpers, using Windows' own clipboard functions. UI thread only.
    //
    // Why not WinForms' Clipboard class: saving the clipboard means reading *every* format on it.
    // WinForms reads unusual formats (embedded objects, file links from Office, Chrome, Explorer)
    // through OLE, and for some of them that corrupts .NET's memory: SuperHotKey crashed that way
    // on 2026-12-21. Here every format is copied as plain bytes, as AutoHotkey's ClipboardAll does.
    internal static class ClipTools
    {
        public const string Busy = "Another program is using the clipboard: try again";

        // A window of ours: Windows needs an owner window to put data on the clipboard.
        public static IntPtr Owner;

        private static uint excludeFormat, historyFormat;

        // Formats whose data isn't a block of memory (bitmaps, palettes, metafiles, private and GDI
        // handles). They can't be copied as bytes; Windows recreates the bitmap ones from CF_DIB.
        private static bool CopyableFormat(uint f)
        {
            if (f == 2 || f == 3 || f == 9 || f == 14) return false;      // BITMAP, METAFILEPICT, PALETTE, ENHMETAFILE
            if (f == 0x80 || f == 0x82 || f == 0x83 || f == 0x8E) return false; // OWNERDISPLAY, DSP* formats
            if (f >= 0x200 && f <= 0x3FF) return false;                   // PRIVATE and GDIOBJ ranges
            if (f >= 0xC000)
            {
                // OLE's bookkeeping formats hold pointers into the program that copied: meaningless
                // (and risky) once copied as bytes. OLE rebuilds what it needs from the real formats.
                StringBuilder name = new StringBuilder(128);
                Native.GetClipboardFormatName(f, name, name.Capacity);
                string n = name.ToString();
                if (n == "DataObject" || n == "Ole Private Data") return false;
            }
            return true;
        }

        private const long MaxSavedBytes = 64L * 1024 * 1024;

        private sealed class Saved
        {
            public readonly List<KeyValuePair<uint, byte[]>> Formats = new List<KeyValuePair<uint, byte[]>>();
        }

        // Copies the selection in the active window and returns it (null, with a message, if
        // nothing was selected). The clipboard is put back as it was.
        // orJustCopied: in a terminal, text that was copied there in the last minute will do too.
        // Programs that handle the mouse themselves (Claude Code, for one) copy what you select at
        // once, and the terminal knows of no selection.
        public static string CopySelection(bool orJustCopied = false)
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            bool terminal = IsTerminal(hwnd);
            Saved saved = Save();
            if (saved == null) { TrayApp.Notify(Busy); return null; }
            string text = null;
            copying = true;
            try
            {
                uint seq = Native.GetClipboardSequenceNumber();
                Input.CtrlTap(terminal ? VK.Insert : 'C');
                DateTime until = DateTime.UtcNow.AddMilliseconds(500);
                while (Native.GetClipboardSequenceNumber() == seq && DateTime.UtcNow < until) Wait(10);
                if (Native.GetClipboardSequenceNumber() != seq)
                {
                    Wait(30); // let the app finish writing every format
                    text = GetText();
                }
            }
            finally
            {
                Restore(saved);
                copying = false;
            }
            if (string.IsNullOrEmpty(text) && orJustCopied && terminal && JustCopied(hwnd, copiedIn, copiedAt, Environment.TickCount)) text = GetText();
            if (!string.IsNullOrEmpty(text)) return text;
            TrayApp.Notify("No text is selected");
            return null;
        }

        private static bool copying;
        private static IntPtr copiedIn;     // the window in front when something was last copied
        private static int copiedAt;

        // Windows says the clipboard has changed. Only when and where is kept, never the text.
        public static void Changed()
        {
            if (copying || Native.GetClipboardOwner() == Owner) return; // our own copying and putting back
            copiedIn = Native.IsClipboardFormatAvailable(ExcludeFormat) ? IntPtr.Zero : Native.GetForegroundWindow(); // not passwords
            copiedAt = Environment.TickCount;
        }

        internal static bool JustCopied(IntPtr hwnd, IntPtr where, int at, int now)
        {
            return hwnd != IntPtr.Zero && where == hwnd && unchecked((uint)(now - at)) <= 60000;
        }

        // In a terminal, Ctrl+C with nothing selected stops the program that's running there. Ctrl+Insert
        // copies too, and does nothing without a selection.
        internal static bool IsTerminal(IntPtr hwnd)
        {
            StringBuilder name = new StringBuilder(64);
            Native.GetClassName(hwnd, name, name.Capacity);
            return Array.IndexOf(new[] { "CASCADIA_HOSTING_WINDOW_CLASS", "ConsoleWindowClass", "mintty" }, name.ToString()) >= 0;
        }

        // Pastes text into the active window, then puts the clipboard back as it was.
        public static void PasteText(string text)
        {
            Saved saved = Save();
            if (saved == null) { TrayApp.Notify(Busy); return; }
            try
            {
                if (!SetText(text)) { TrayApp.Notify(Busy); return; }
                Input.CtrlTap('V');
                Wait(250); // the app reads the clipboard while handling Ctrl+V
            }
            finally
            {
                Restore(saved);
            }
        }

        public static void PastePlain()
        {
            string text = GetText();
            if (string.IsNullOrEmpty(text)) { TrayApp.Notify("The clipboard has no text"); return; }
            PasteText(text);
        }

        public static void SearchSelection(string urlTemplate)
        {
            string text = CopySelection(true);
            if (text == null) return;
            text = text.Trim();
            if (text.Length == 0) return;
            // Not between the two halves of an emoji: that can't be put in a web address.
            if (text.Length > 1000) text = text.Substring(0, char.IsHighSurrogate(text[999]) ? 999 : 1000);
            WindowTools.Start(urlTemplate.Replace("{q}", Uri.EscapeDataString(text)), "");
        }

        // The clipboard's text, or null.
        public static string GetText()
        {
            if (!Open()) return null;
            try
            {
                IntPtr h = Native.GetClipboardData(Native.CF_UNICODETEXT);
                if (h == IntPtr.Zero) return null;
                IntPtr p = Native.GlobalLock(h);
                if (p == IntPtr.Zero) return null;
                try
                {
                    // At most the block's size, even if the text isn't properly terminated.
                    int maxChars = (int)Math.Min((long)Native.GlobalSize(h).ToUInt64() / 2, int.MaxValue);
                    string s = Marshal.PtrToStringUni(p, maxChars);
                    int nul = s.IndexOf('\0');
                    return nul >= 0 ? s.Substring(0, nul) : s;
                }
                finally
                {
                    Native.GlobalUnlock(h);
                }
            }
            finally
            {
                Native.CloseClipboard();
            }
        }

        // Puts text on the clipboard (left out of Windows' clipboard history). For our own
        // temporary use: the user's clipboard is restored afterwards.
        private static bool SetText(string text)
        {
            if (!Open()) return false;
            try
            {
                Native.EmptyClipboard();
                byte[] bytes = new byte[(text.Length + 1) * 2];
                Encoding.Unicode.GetBytes(text, 0, text.Length, bytes, 0);
                bool ok = Put(Native.CF_UNICODETEXT, bytes);
                MarkPrivate();
                return ok;
            }
            finally
            {
                Native.CloseClipboard();
            }
        }

        // Best effort: copies every format that is a block of memory, as bytes. Null if the
        // clipboard can't be opened: then leave it alone, as it couldn't be put back.
        private static Saved Save()
        {
            Saved saved = new Saved();
            if (!Open()) return null;
            try
            {
                long total = 0;
                uint f = 0;
                while ((f = Native.EnumClipboardFormats(f)) != 0)
                {
                    if (!CopyableFormat(f) || f == ExcludeFormat || f == HistoryFormat) continue;
                    IntPtr h = Native.GetClipboardData(f);
                    if (h == IntPtr.Zero) continue;
                    long size = (long)Native.GlobalSize(h).ToUInt64();
                    if (size <= 0 || total + size > MaxSavedBytes) continue;
                    IntPtr p = Native.GlobalLock(h);
                    if (p == IntPtr.Zero) continue;
                    try
                    {
                        byte[] data = new byte[size];
                        Marshal.Copy(p, data, 0, (int)size);
                        saved.Formats.Add(new KeyValuePair<uint, byte[]>(f, data));
                        total += size;
                    }
                    finally
                    {
                        Native.GlobalUnlock(h);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write("Saving the clipboard failed: " + e.Message);
            }
            finally
            {
                Native.CloseClipboard();
            }
            return saved;
        }

        private static void Restore(Saved saved)
        {
            if (!Open(100))
            {
                Log.Write("Restoring the clipboard failed: another program kept it open");
                return;
            }
            try
            {
                Native.EmptyClipboard();
                foreach (KeyValuePair<uint, byte[]> kv in saved.Formats) Put(kv.Key, kv.Value);
                // The original is already in the clipboard history; don't add it twice.
                if (saved.Formats.Count > 0) MarkPrivate();
            }
            catch (Exception e)
            {
                Log.Write("Restoring the clipboard failed: " + e.Message);
            }
            finally
            {
                Native.CloseClipboard();
            }
        }

        private static bool Put(uint format, byte[] data)
        {
            IntPtr h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, new UIntPtr((ulong)Math.Max(1, data.Length)));
            if (h == IntPtr.Zero) return false;
            IntPtr p = Native.GlobalLock(h);
            if (p == IntPtr.Zero) { Native.GlobalFree(h); return false; }
            Marshal.Copy(data, 0, p, data.Length);
            Native.GlobalUnlock(h);
            if (Native.SetClipboardData(format, h) != IntPtr.Zero) return true; // Windows owns it now
            Native.GlobalFree(h);
            return false;
        }

        // Tells Windows' clipboard history (Win+V) and cloud clipboard to skip what's on the clipboard.
        private static void MarkPrivate()
        {
            Put(ExcludeFormat, new byte[4]);
            Put(HistoryFormat, new byte[4]); // CanIncludeInClipboardHistory = 0
        }

        private static uint ExcludeFormat
        {
            get
            {
                if (excludeFormat == 0) excludeFormat = Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
                return excludeFormat;
            }
        }

        private static uint HistoryFormat
        {
            get
            {
                if (historyFormat == 0) historyFormat = Native.RegisterClipboardFormat("CanIncludeInClipboardHistory");
                return historyFormat;
            }
        }

        // Waits, but keeps answering messages other programs *send* us (not posted ones, so no
        // other SuperHotKey action runs meanwhile). Needed because SuperHotKey is often the
        // clipboard's owner: when the app we pressed Ctrl+C in takes the clipboard over, Windows
        // makes it wait until the owner has answered. A plain Sleep made every copy time out.
        private static void Wait(int ms)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(ms);
            Native.MSG msg;
            do
            {
                Native.PeekMessage(out msg, IntPtr.Zero, 0, 0, Native.PM_NOREMOVE);
                Thread.Sleep(5);
            }
            while (DateTime.UtcNow < until);
        }

        // The clipboard is often briefly held open by another program. Wait, not Sleep: that
        // program may itself be waiting for our answer (see Wait).
        private static bool Open()
        {
            return Open(10);
        }

        private static bool Open(int tries)
        {
            for (int i = 0; i < tries; i++)
            {
                if (Native.OpenClipboard(Owner)) return true;
                Wait(20);
            }
            return false;
        }
    }

    // Ctrl+CapsLock: copy the selection, offer the changes, paste the result back.
    internal static class CaseMenu
    {
        private static ContextMenuStrip menu;
        private static string pendingText;
        private static IntPtr targetWindow;

        public static void Show(IHost host)
        {
            targetWindow = Native.GetForegroundWindow();
            pendingText = ClipTools.CopySelection();
            if (pendingText == null) return;

            if (menu == null) menu = Build();
            host.ShowPopup(menu);
        }

        private static ContextMenuStrip Build()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            Add(m, "&UPPERCASE", TextTools.Upper);
            Add(m, "&lowercase", TextTools.Lower);
            Add(m, "&Title Case", TextTools.Title);
            Add(m, "&Sentence case", TextTools.Sentence);
            m.Items.Add(new ToolStripSeparator());
            Add(m, "&Fix Linebreaks", TextTools.FixLinebreaks);
            Add(m, "&Reverse", TextTools.Reverse);
            return m;
        }

        private static void Add(ContextMenuStrip m, string text, Func<string, string> change)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += delegate
            {
                string source = pendingText;
                IntPtr target = targetWindow;
                pendingText = null;
                if (source == null) return;
                string result = change(source);
                // Run after the menu has closed and focus can go back to the original window.
                m.BeginInvoke((Action)delegate
                {
                    Native.SetForegroundWindow(target);
                    Thread.Sleep(50);
                    ClipTools.PasteText(result);
                });
            };
            m.Items.Add(item);
        }
    }
}
