using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SuperHotKey
{
    // Quick note: adds the selected text to a text file, with the date and time. UI thread.
    internal static class Notes
    {
        public const string DefaultFile = "Quick notes.txt";

        // name: a full path, or a name in Documents. Null if it can't be a file.
        public static string PathOf(string name)
        {
            name = Environment.ExpandEnvironmentVariables(name.Trim().Trim('"'));
            if (name.Length == 0) name = DefaultFile;
            if (name.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || name.IndexOfAny(new[] { '*', '?' }) >= 0) return null;
            if (Path.GetFileName(name).Length == 0) return null;
            if (Path.GetExtension(name).Length == 0) name += ".txt";
            try { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), name); }
            catch (ArgumentException) { return null; }
        }

        public static void AddSelection(string file)
        {
            string text = ClipTools.CopySelection(true);
            if (text == null) return;
            text = Clean(text);
            if (text.Length == 0) { TrayApp.Notify("The selected text is empty"); return; }
            try
            {
                Add(file, text, DateTime.Now);
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)) throw;
                Log.Write("Quick note not saved: " + e.Message);
                TrayApp.Notify("Note not saved. " + e.Message);
                return;
            }
            TrayApp.Notify("Note added: " + Preview(text));
        }

        public static void Open(string file, string addKeys)
        {
            if (File.Exists(file)) { WindowTools.Start(file, ""); return; }
            TrayApp.Notify("No notes yet" + (addKeys == null ? "" : ". To add one, select text and press " + addKeys));
        }

        // Only ever adds to the end: what's in the file stays as it is.
        internal static void Add(string file, string text, DateTime now)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using (FileStream f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                Encoding encoding = new UTF8Encoding(false);
                string before = "";
                if (f.Length > 0)
                {
                    StreamReader r = new StreamReader(f, encoding, true); // not disposed: that closes the file
                    string all = r.ReadToEnd();
                    if (r.CurrentEncoding is UnicodeEncoding) encoding = new UnicodeEncoding(r.CurrentEncoding.CodePage == 1201, false);
                    // An empty line between two notes.
                    if (all.Length > 0) before = all.EndsWith("\n") ? "\r\n" : "\r\n\r\n";
                }
                byte[] bytes = encoding.GetBytes(before + now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + "\r\n" + text + "\r\n");
                f.Seek(0, SeekOrigin.End);
                f.Write(bytes, 0, bytes.Length);
            }
        }

        // Without empty lines around it, and with Windows' line ends.
        internal static string Clean(string text)
        {
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int from = 0, to = lines.Length;
            while (from < to && lines[from].Trim().Length == 0) from++;
            while (to > from && lines[to - 1].Trim().Length == 0) to--;
            return string.Join("\r\n", lines, from, to - from).TrimEnd();
        }

        internal static string Preview(string text)
        {
            string line = text.Replace("\r\n", " ").Trim();
            if (line.Length <= 60) return line;
            return line.Substring(0, char.IsHighSurrogate(line[59]) ? 59 : 60).TrimEnd() + "\u2026";
        }
    }
}
