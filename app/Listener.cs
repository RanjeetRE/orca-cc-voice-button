using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CCVoiceButton {
  interface IListener { bool Ensure(); bool Start(out string error); string Text(); bool Recording(); string Stop(); void Cancel(); void Close(); int Uses { get; } void Tidy(); }

  // A hidden Claude Code in its own hidden console window. Keys are put into its console input and
  // its screen is read back, so nothing passes through Orca and it reacts within milliseconds.
  class ClaudeListener : IListener {
    readonly string data, claude, heard; public Action<string> Ask = delegate { }; public Func<System.Drawing.Point> Where = delegate { return new System.Drawing.Point(200, 200); }; IntPtr proc = IntPtr.Zero, job, hin = new IntPtr(-1), hout = new IntPtr(-1); int pid; string empty = ""; int uses; DateTime sent = DateTime.MinValue, blocked = DateTime.MinValue; bool waiting;
    readonly object gate = new object();
    public ClaudeListener(string data, string claude) { this.data = data; this.claude = claude; heard = Path.Combine(data, "heard.txt"); }
    public int Uses { get { return uses; } }
    static IntPtr Bad { get { return new IntPtr(-1); } }
    bool Alive { get { return proc != IntPtr.Zero && N.WaitForSingleObject(proc, 0) == 258; } }

    static IntPtr CleanEnv() {   // no Orca or Claude session of somebody else goes along
      var sb = new StringBuilder(); var l = new List<string>();
      foreach (DictionaryEntry e in Environment.GetEnvironmentVariables()) { var k = (string)e.Key; if (Regex.IsMatch(k, "^(ORCA_|CLAUDECODE|CLAUDE_)", RegexOptions.IgnoreCase)) continue; l.Add(k + "=" + e.Value); }
      l.Add("CLAUDE_CODE_ENABLE_PROMPT_SUGGESTION=false"); l.Add("CLAUDE_CODE_SKIP_PROMPT_HISTORY=1");   // spoken words are not saved
      l.Sort(StringComparer.OrdinalIgnoreCase);
      foreach (var s in l) sb.Append(s).Append('\0'); sb.Append('\0');
      return Marshal.StringToHGlobalUni(sb.ToString());
    }
    // Dictation on, and a hook that hands every spoken sentence to us and blocks it, so Claude never answers here.
    void WriteSettings(string file) {
      Func<string, string> q = delegate(string x) { return "\"" + x.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; };
      var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
      File.WriteAllText(file, "{\n  \"voice\": { \"enabled\": true, \"mode\": \"tap\" },\n  \"prefersReducedMotion\": true,\n  \"hooks\": { \"UserPromptSubmit\": [ { \"hooks\": [ { \"type\": \"command\", \"command\": " + q(exe) + ", \"args\": [\"--hook\", " + q(data) + "], \"timeout\": 25, \"onFailure\": \"block\" } ] } ] }\n}\n", new UTF8Encoding(false));
    }
    void Launch() {
      Close();
      // Claude Code, unchanged, with the person's own sign-in. No tools and no MCP servers: it only listens.
      var work = Path.Combine(data, "listener"); Directory.CreateDirectory(work); var cfg = Path.Combine(data, "settings.json"); WriteSettings(cfg);
      string args = " --settings \"" + cfg + "\" --model haiku --no-chrome --strict-mcp-config --tools \"\"";
      var cmd = new StringBuilder(claude.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "\"" + claude + "\"" + args : "cmd.exe /d /s /c \"\"" + claude + "\"" + args + "\"");
      var si = new N.STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(N.STARTUPINFO)); si.flags = 1 | 8; si.show = N.SW_HIDE; si.cchX = 220; si.cchY = 60; si.title = "CC Voice Button";
      N.PROCESS_INFORMATION pi; var env = CleanEnv();
      // new console, unicode environment, suspended until it is in the job that ends it together with us
      if (!N.CreateProcessW(null, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x10 | 0x400 | 0x4, env, work, ref si, out pi)) throw new Exception("Claude did not start (" + Marshal.GetLastWin32Error() + ")");
      Marshal.FreeHGlobal(env);
      job = N.CreateJobObjectW(IntPtr.Zero, null); var info = new byte[144]; info[17] = 0x20; N.SetInformationJobObject(job, 9, info, info.Length); N.AssignProcessToJobObject(job, pi.hProcess);
      N.ResumeThread(pi.hThread); N.CloseHandle(pi.hThread); proc = pi.hProcess; pid = pi.pid; uses = 0;
      N.SetConsoleCtrlHandler(IntPtr.Zero, true);
      for (int i = 0; i < 100; i++) { N.FreeConsole(); if (N.AttachConsole(pid)) break; Thread.Sleep(50); }
      N.SetConsoleCtrlHandler(IntPtr.Zero, true);
      hin = N.CreateFileW("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); hout = N.CreateFileW("CONOUT$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
      if (hin == Bad || hout == Bad) throw new Exception("Claude's hidden window cannot be read (" + Marshal.GetLastWin32Error() + ")");
      Size(4, 200);
    }
    // Claude's input box shows less than half of its window's height and then scrolls, so a long talk would run out of sight.
    // Nobody looks at this window: tiny letters make it tall enough for the 10 minutes Claude listens at most.
    bool Size(int letter, int rows) {
      var f = new N.FONT(); f.cb = Marshal.SizeOf(typeof(N.FONT)); f.Y = (short)letter; f.fam = 54; f.weight = 400; f.face = "Consolas"; N.SetCurrentConsoleFontEx(hout, false, ref f);
      N.CSBI c; if (!N.GetConsoleScreenBufferInfo(hout, out c)) return false; var most = N.GetLargestConsoleWindowSize(hout); int w = Math.Max(80, Math.Min(letter > 8 ? 120 : 220, (int)most.X)), h = Math.Max(25, Math.Min(rows, (int)most.Y));
      var r = new N.SMALL_RECT(); r.R = (short)(Math.Min(w, (int)c.size.X) - 1); r.B = (short)(Math.Min(h, c.win.B - c.win.T + 1) - 1); N.SetConsoleWindowInfo(hout, true, ref r);   // first inside both sizes, then the new one
      N.SetConsoleScreenBufferSize(hout, new N.COORD(w, h)); r.R = (short)(w - 1); r.B = (short)(h - 1); return N.SetConsoleWindowInfo(hout, true, ref r);
    }
    List<string> look; DateTime looked = DateTime.MinValue;   // one look at the screen serves everybody for a moment
    public List<string> Rows() {
      if (look != null && (DateTime.UtcNow - looked).TotalMilliseconds < 20) return look; look = null;
      var l = new List<string>(); N.CSBI c; if (hout == Bad || !N.GetConsoleScreenBufferInfo(hout, out c)) return l;
      int w = c.win.R - c.win.L + 1; var b = new char[w]; int n;   // row by row: a wide sign takes two places but is one letter, and would shift all rows after it
      for (int y = c.win.T; y <= c.win.B; y++) { if (!N.ReadConsoleOutputCharacterW(hout, b, w, new N.COORD(c.win.L, y), out n)) break; l.Add(new string(b, 0, n).TrimEnd(' ', '\0')); }
      look = l; looked = DateTime.UtcNow; return l;
    }
    void Key(char ch, int vk, int ctrl) {
      var r = new N.INPUT_RECORD[2]; for (int i = 0; i < 2; i++) { r[i].type = 1; r[i].down = i == 0 ? 1 : 0; r[i].repeat = 1; r[i].vk = (short)vk; r[i].ch = ch; r[i].ctrl = ctrl; }
      int n; N.WriteConsoleInputW(hin, r, 2, out n);
    }
    public void TypeForTest(string s) { foreach (var ch in s) { Key(ch, 0, 0); Thread.Sleep(8); } }
    public void ClearForTest() { Clear(); }
    public void EnterForTest() { Key('\r', 13, 0); }
    const string Rule = "^[\u2500\u2501-]{8}";
    static bool Sign(string t) { return t.StartsWith("\u276F") || t.StartsWith(">"); }   // Claude draws one or the other
    static string Clean(string t) { return Regex.Replace(t, "[\u2581-\u258F\u2588\u00A0]", " ").Trim(); }
    // The input line stands between two rules at the bottom.
    static int InputRow(List<string> rows) { for (int k = rows.Count - 1; k > 0; k--) if (Sign(rows[k].TrimStart()) && Regex.IsMatch(rows[k - 1].Trim(), Rule)) return k; return -1; }
    static string Prompt(List<string> rows) {
      int i = InputRow(rows); if (i < 0) return null; var sb = new StringBuilder(rows[i].TrimStart().Substring(1).Trim());
      for (int k = i + 1; k < rows.Count; k++) { var t = rows[k].Trim(); if (Regex.IsMatch(t, Rule)) break; if (t.Length > 0) sb.Append(' ').Append(t); }
      return Clean(sb.ToString());
    }
    // The last sentence Claude submitted, shown above the input line a moment after the second tap.
    static string Submitted(List<string> rows) {
      int i = InputRow(rows); for (int k = i - 2; k >= 0; k--) {
        if (!rows[k].StartsWith("\u276F ") && !rows[k].StartsWith("> ")) continue;
        var sb = new StringBuilder(rows[k].Substring(2).Trim()); for (int m = k + 1; m < i && rows[m].StartsWith("  ") && rows[m].Trim().Length > 0 && !rows[m].TrimStart().StartsWith("\u23BF"); m++) sb.Append(' ').Append(rows[m].Trim());
        return Clean(sb.ToString());
      } return null;
    }
    // What the microphone does stands under the input box or in a short line just above it. The rows further up hold your own words, so they do not count.
    static bool Near(List<string> rows, string what) {
      int i = InputRow(rows), end = rows.Count - 1; while (end > 0 && !Regex.IsMatch(rows[end].Trim(), Rule)) end--;
      for (int k = 0; k < rows.Count; k++) if ((k > end || ((i < 0 || (k < i && k >= i - 4)) && rows[k].Trim().Length < 60)) && Regex.IsMatch(rows[k], what, RegexOptions.IgnoreCase)) return true; return false;
    }
    static bool Rec(List<string> rows) { return Near(rows, "tap to send|\u25CF\\s*REC"); }
    static bool Busy(List<string> rows) { return Near(rows, "transcribing|finalizing"); }
    static bool Hint(string p) { return p != null && Regex.IsMatch(p, "^Try \""); }

    public bool Ensure() {
      lock (gate) {
        if (Alive && Prompt(Rows()) != null) return true;
        Launch();
        // The first time, Claude may ask something (trust this folder? sign in?). Then its window is shown:
        // those questions are for the person to answer, never for this program.
        bool shown = false; var win = N.GetConsoleWindow();
        for (int i = 0; i < 6000; i++) {
          if (Prompt(Rows()) != null) { if (shown) { N.ShowWindow(win, N.SW_HIDE); Size(4, 200); Ask(null); } Thread.Sleep(500); Clear(); TypeForTest("warming up"); Key('\r', 13, 0); sent = DateTime.UtcNow; waiting = true; return true; }
          if (!Alive) return false; if (!shown && (i == 80 || (i > 12 && i % 5 == 0 && Rows().Exists(delegate(string r) { return r.IndexOf("to confirm", StringComparison.OrdinalIgnoreCase) >= 0; })))) { shown = true; var at = Where(); Size(16, 30); Thread.Sleep(300); N.ShowWindow(win, 4); N.SetWindowPos(win, new IntPtr(-1), at.X, at.Y, 0, 0, 0x51); N.SetWindowPos(win, new IntPtr(-2), 0, 0, 0, 0, 0x13); Ask("Answer Claude's question in the window that opened"); } Thread.Sleep(100);
        }
        return false;
      }
    }
    void Clear() {
      for (int i = 0; i < 12; i++) { var p = Prompt(Rows()); if (p == "" || Hint(p)) { empty = p; return; } Key('\x15', 0x55, 8); Thread.Sleep(60); }
      empty = Prompt(Rows()) ?? "";   // whatever is left is a hint, not text
    }
    public bool Start(out string error) {
      error = null; if (!Ensure()) { error = "Claude did not start"; return false; }
      // The last sentence must be blocked and put back in the line before it can be cleared
      while (waiting) { Tidy(); Thread.Sleep(40); } while ((DateTime.UtcNow - blocked).TotalMilliseconds < 450) Thread.Sleep(30);
      Clear(); try { File.Delete(heard); } catch { }
      Key(' ', 0x20, 0); uses++;
      for (int i = 0; i < 150; i++) { Thread.Sleep(30); if (Rec(Rows())) return true; }
      foreach (var r in Rows()) if (Regex.IsMatch(r, "microphone|dictation|voice|speech|/login", RegexOptions.IgnoreCase)) error = r.Trim();
      if (error == null) error = "Claude's dictation did not start"; Key('\x1b', 27, 0); return false;
    }
    public bool Recording() { return Rec(Rows()); }
    public string Text() { var p = Prompt(Rows()) ?? ""; return p == empty || Hint(p) ? "" : p; }
    string Heard() { try { if (!File.Exists(heard)) return null; var s = File.ReadAllText(heard); File.Delete(heard); return s; } catch { return null; } }
    // Tap again: with three or more words Claude submits the sentence, and our hook blocks it there.
    // A long sentence is shown shortened on Claude's screen, so its exact words come from the hook.
    const int Short = 1000;
    public string Stop() {
      var rows = Rows(); var old = Submitted(rows); string last = Text(), seen = null; bool tapped = Rec(rows); if (tapped) Key(' ', 0x20, 0);
      var t0 = DateTime.UtcNow; var quiet = t0; var gone = DateTime.MaxValue;
      while ((DateTime.UtcNow - t0).TotalSeconds < 20) {
        Thread.Sleep(25); rows = Rows(); var t = Text(); var now = DateTime.UtcNow; if (t.Length > last.Length || (t.Length > 0 && !last.StartsWith(t))) { last = t; quiet = now; }   // fewer words for a moment is not the end result
        var h = Heard(); if (h != null) { sent = now.AddSeconds(-8); waiting = false; blocked = now; return h.Trim(); }
        if (seen == null) { var s = Submitted(rows); if (s != null && s != old) { if (s.Length < Short && s.Length + 40 > last.Length) { sent = now; waiting = true; return s; } seen = s; gone = now; } }
        if (Rec(rows) || Busy(rows)) { quiet = now; continue; }
        if (seen != null) { if ((now - gone).TotalSeconds > 5) break; continue; }
        if ((now - quiet).TotalMilliseconds > (tapped && last.Split(' ').Length > 2 ? 10000 : t.Length == 0 ? 1600 : 700)) break;   // one or two words stay in the line; silence leaves nothing
      }
      if (seen != null && seen.Length > last.Length) last = seen; Clear(); return last.Trim();
    }
    // The hook writes the sentence down a moment after we have it from the screen. Take it away, so nothing spoken stays on disk.
    public void Tidy() { if (waiting && (Heard() != null || (DateTime.UtcNow - sent).TotalSeconds > 8)) { waiting = false; blocked = DateTime.UtcNow; } }
    public void Cancel() { if (!Alive) return; Key('\x1b', 27, 0); Thread.Sleep(150); Clear(); try { File.Delete(heard); } catch { } }
    public void Close() {
      if (hin != Bad) N.CloseHandle(hin); if (hout != Bad) N.CloseHandle(hout); hin = hout = Bad; N.FreeConsole();
      if (proc != IntPtr.Zero) { N.TerminateProcess(proc, 0); N.CloseHandle(proc); proc = IntPtr.Zero; } if (job != IntPtr.Zero) { N.CloseHandle(job); job = IntPtr.Zero; }
    }
  }

  // Plays a script instead of listening, for tests: "first words|first words and more|Final text."
  class FakeListener : IListener {
    readonly string[] steps; DateTime t0; bool on; public FakeListener(string s) { steps = s.Split('|'); }
    public int Uses { get { return 0; } } public bool Ensure() { return true; } public void Close() { }
    public bool Start(out string e) { e = null; Thread.Sleep(200); t0 = DateTime.UtcNow; on = true; return true; }
    public bool Recording() { return on; } public void Cancel() { on = false; } public void Tidy() { }
    public string Text() { int i = (int)((DateTime.UtcNow - t0).TotalMilliseconds / 350) - 1; return i < 0 ? "" : steps[Math.Min(i, Math.Max(0, steps.Length - 2))]; }
    public string Stop() { on = false; Thread.Sleep(200); return steps[steps.Length - 1]; }
  }
}
