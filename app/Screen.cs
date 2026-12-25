using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

namespace CCVoiceButton {
  // Finds Orca's message box and the first free spot in the row of buttons under it, and types into the box.
  // It goes by the kind and place of things, not by their names, so Orca's language does not matter.
  // What one look at Orca's window found.
  enum Found { Row, Nothing, Menu, Unsure }
  class Seen { public Found What; public Rect Mic = Rect.Empty, Above = Rect.Empty; public bool Text, Full, Follow; public Rect[] Row = new Rect[0]; public int Times = 1; public DateTime First = DateTime.UtcNow; public Rect Window = Rect.Empty, Band = Rect.Empty; }

  // Keeps the mic calm. Orca rebuilds the message box when you switch chats, and for most of a second a look at it can
  // find nothing, or half of it. A button that belongs there would not move, so ours does not either: it stays where it
  // is until something else is certain. It moves at once only when it hangs on a button that moves, or stands on one.
  class Steady {
    Rect cur = Rect.Empty; bool text; DateTime since = DateTime.MaxValue, odd = DateTime.MaxValue, calm = DateTime.MinValue; public bool Faded;
    static bool Same(Rect a, Rect b) { return a.IsEmpty || b.IsEmpty ? a.IsEmpty == b.IsEmpty : Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1 && Math.Abs(a.Width - b.Width) <= 1 && Math.Abs(a.Height - b.Height) <= 1; }
    static bool Hits(Rect a, Rect[] row) { if (!a.IsEmpty) foreach (var b in row) { var c = Rect.Intersect(a, b); if (!c.IsEmpty && c.Width > 2 && c.Height > 2) return true; } return false; }
    // Not sure for a moment: fade, do not blink. Full again only after a quiet quarter of a second, so it changes once.
    void Doubt(bool yes, DateTime now) {
      if (yes) { if (odd == DateTime.MaxValue) odd = now; calm = DateTime.MaxValue; if ((now - odd).TotalMilliseconds >= 120) Faded = true; }
      else { odd = DateTime.MaxValue; if (calm == DateTime.MaxValue) calm = now; if (Faded && (now - calm).TotalMilliseconds >= 250) Faded = false; }
    }
    public Rect Next(Seen g, DateTime now, bool front, bool busy, out bool withText) {
      if (!front || g == null) { cur = Rect.Empty; since = odd = DateTime.MaxValue; Faded = false; withText = false; return cur; }
      if (g.What != Found.Row) {
        if (since == DateTime.MaxValue) since = now; double wait = g.What == Found.Menu ? 120 : g.What == Found.Unsure ? 900 : 700;
        if ((now - since).TotalMilliseconds >= wait && (g.What != Found.Nothing || g.Times >= 3)) cur = Rect.Empty;
        Doubt(true, now); withText = text; return cur;
      }
      since = DateTime.MaxValue; var want = g.Full ? (busy ? g.Above : Rect.Empty) : g.Mic; bool t = g.Text && !g.Full;
      if (!Same(want, cur) || t != text) { 
        // Still a free spot in the same row? Then there is no hurry: wait a second and a half, buttons may still be coming.
        double wait = !cur.IsEmpty && g.Band.Contains(cur) ? 1500 : 300;
        if (g.Follow || Hits(cur, g.Row) || (g.Times >= 2 && (now - g.First).TotalMilliseconds >= wait)) { cur = want; text = t; } }
      Doubt(!Same(want, cur), now); withText = text; return cur;
    }
  }

  interface IBox { bool Focused(); string Value(); void Edit(int back, string add); }

  class Target : IBox {
    readonly string app; public volatile bool Front; Rect place = Rect.Empty; public Rect Perm { get { return place; } set { place = value; } } public AutomationElement Box; AutomationElement perm; IntPtr hwnd; public IntPtr Window { get { return hwnd; } } readonly object gate = new object(); DateTime lastFind = DateTime.MinValue;
    public Target(string app) { this.app = app; }
    static bool Ok(Rect r) { return !r.IsEmpty && r.Width > 5 && r.Height > 5; }

    protected virtual IntPtr Foreground() {
      var h = N.GetForegroundWindow(); int pid; N.GetWindowThreadProcessId(h, out pid);
      try { using (var p = Process.GetProcessById(pid)) if (string.Equals(p.ProcessName, app, StringComparison.OrdinalIgnoreCase)) return h; } catch { }
      return IntPtr.Zero;
    }
    // Look again soon after anything new, and then every second; that only reads the row, which is quick.
    static readonly int[] Looks = { 130, 200, 300, 500, 1000 }; int look; DateTime nextLook = DateTime.MinValue;
    public volatile Seen Last; Rect[] rects = new Rect[0]; double high, drop, room; bool full; Rect above = Rect.Empty, band = Rect.Empty;
    // Called a few times a second from a background thread.
    public void Refresh() {
      var h = Foreground(); Front = h != IntPtr.Zero && !N.IsIconic(h); if (!Front) return;
      var now = DateTime.UtcNow; bool alive = false;
      if (h == hwnd && perm != null && Box != null) try {
        var c = perm.Current; var r = c.BoundingRectangle; alive = Ok(r) && !c.IsOffscreen && Near(Box, r);
        if (alive) { bool moved = r != place; var over = Cover(r); if (over != Found.Row) Tell(new Seen { What = over }); else if (moved || Last == null || Last.What != Found.Row) { Perm = r; Tell(Shape(moved)); } if (moved) look = 0; }
      } catch { alive = false; }
      if (h == hwnd && alive && now < nextLook) return;
      if ((now - lastFind).TotalMilliseconds < 110) return; lastFind = now;
      var was = Last; bool lost = h != hwnd || !alive; hwnd = h; if (lost || !Settle()) Find(h);
      look = was != null && Last != null && was.What == Last.What && was.Mic == Last.Mic ? Math.Min(look + 1, Looks.Length - 1) : 0; nextLook = DateTime.UtcNow.AddMilliseconds(Looks[look]);
    }
    // The same answer as before counts as one more time; a new one starts at once.
    void Tell(Seen g) {
      var p = Last; N.RECT w; if (hwnd != IntPtr.Zero && N.GetWindowRect(hwnd, out w)) g.Window = new Rect(w.L, w.T, Math.Max(0, w.R - w.L), Math.Max(0, w.B - w.T));
      if (p != null && p.What == g.What && p.Mic == g.Mic && p.Text == g.Text && p.Full == g.Full) { g.Times = p.Times + 1; g.First = p.First; g.Follow |= p.Follow; } Last = g;
    }
    // Where the mic goes, seen from the thing it hangs on.
    Seen Shape(bool follow) {
      var a = Perm; var m = new Rect(Math.Round(a.Right + high * 0.12), Math.Round(a.Top + a.Height / 2 + drop - high / 2), high, high); bool text = room > high * (Wide / Tall + 0.3); if (text) m.Width = high * Wide / Tall;
      return new Seen { What = Found.Row, Mic = m, Text = text, Full = full, Above = above, Row = rects, Band = band, Follow = follow };
    }
    static bool Same(AutomationElement x, AutomationElement y) { try { return x == null || y == null ? x == y : Automation.Compare(x, y); } catch { return false; } }
    // Orca makes a new message box when it redraws a chat; an old one is dead or has no place any more.
    static bool Near(AutomationElement e, Rect r) {
      try { if (e == null || e.Current.ControlType != ControlType.Edit) return false; var q = e.Current.BoundingRectangle; double d = r.Top - q.Bottom; return Ok(q) && d > -20 && d < 120 && q.Left < r.Right && q.Right > r.Left; } catch { return false; }
    }
    // Is something else drawn over the button? A menu: yes. Something that holds the whole box: Orca may just be rebuilding it.
    protected virtual Found Cover(Rect r) {
      try {
        var top = AutomationElement.FromPoint(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)); var e = top; for (int i = 0; i < 4 && e != null; i++) { if (Automation.Compare(e, perm)) return Found.Row; e = TreeWalker.ControlViewWalker.GetParent(e); }
        var q = top.Current.BoundingRectangle; if (Math.Abs(q.X - r.X) < 5 && Math.Abs(q.Y - r.Y) < 5 && Math.Abs(q.Width - r.Width) < 9) return Found.Row;   // the same button, made anew
        return Ok(q) && q.Contains(Box.Current.BoundingRectangle) ? Found.Unsure : Found.Menu;
      } catch { return Found.Unsure; }
    }
    static readonly ControlType[] Kinds = { ControlType.Button, ControlType.ComboBox, ControlType.CheckBox, ControlType.SplitButton, ControlType.MenuItem, ControlType.Hyperlink, ControlType.Text, ControlType.Image };
    static readonly System.Windows.Automation.Condition Things = new OrCondition(Array.ConvertAll<ControlType, System.Windows.Automation.Condition>(Kinds, delegate(ControlType t) { return new PropertyCondition(AutomationElement.ControlTypeProperty, t); }));
    static CacheRequest Facts() { var c = new CacheRequest(); foreach (var p in new[] { AutomationElement.BoundingRectangleProperty, AutomationElement.ControlTypeProperty, AutomationElement.IsOffscreenProperty, AutomationElement.HasKeyboardFocusProperty, AutomationElement.ClassNameProperty }) c.Add(p); return c; }
    AutomationElement area;   // the part of the window that holds the message box and its row of buttons

    // The whole window: which message box is it? The one with the keyboard, or else the first with buttons under it.
    void Find(IntPtr h) {
      AutomationElement box = null, holder = null;
      try {
        AutomationElementCollection edits; using (Facts().Activate()) edits = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
        var l = new List<AutomationElement>(); foreach (AutomationElement e in edits) if (!e.Cached.IsOffscreen && Ok(e.Cached.BoundingRectangle) && e.Cached.ClassName.IndexOf("ProseMirror") >= 0) { if (e.Cached.HasKeyboardFocus) l.Insert(0, e); else l.Add(e); }
        foreach (var e in l) { var p = e; for (int up = 0; up < 5 && box == null; up++) { p = TreeWalker.ControlViewWalker.GetParent(p); if (p == null) break; if (Row(p, e.Cached.BoundingRectangle).Count >= 3) { box = e; holder = p; } } if (box != null) break; }
      } catch { }
      lock (gate) { area = holder; Box = box; } if (box == null || !Settle()) { perm = null; Tell(new Seen { What = Found.Nothing }); }
    }
    // Everything that stands in the row under the box, from left to right.
    static List<AutomationElement> Row(AutomationElement holder, Rect q) {
      AutomationElementCollection all; using (Facts().Activate()) all = holder.FindAll(TreeScope.Descendants, Things);
      double top = 0, bottom = 0; foreach (AutomationElement b in all) { var r = b.Cached.BoundingRectangle; if (b.Cached.ControlType == ControlType.Button && !b.Cached.IsOffscreen && Ok(r) && r.Top > q.Bottom - 20 && r.Top < q.Bottom + 40 && r.Left > q.Left - 30 && r.Right < q.Right + 90 && (bottom == 0 || r.Top < top)) { top = r.Top; bottom = r.Bottom; } }
      var row = new List<AutomationElement>(); if (bottom == 0) return row;
      foreach (AutomationElement b in all) { var r = b.Cached.BoundingRectangle; if (b.Cached.IsOffscreen || !Ok(r) || r.Width > q.Width * 0.7 || r.Left < q.Left - 30 || r.Right > q.Right + 90) continue; double both = Math.Min(r.Bottom, bottom) - Math.Max(r.Top, top); if (both > Math.Min(r.Height, bottom - top) * 0.4) row.Add(b); }
      row.Sort(delegate(AutomationElement x, AutomationElement y) { return x.Cached.BoundingRectangle.Left.CompareTo(y.Cached.BoundingRectangle.Left); }); return row;
    }
    // Our place is the first free spot in that row, after the group at the left. It hangs on the thing left of it and moves along with it.
    bool Settle() {
      try {
        var q = Box.Current.BoundingRectangle; if (!Ok(q)) return false; var row = Row(area, q); if (row.Count < 3) return false;
        double size = 0, mid = 0, free = 0; foreach (var b in row) { var r = b.Cached.BoundingRectangle; if (b.Cached.ControlType == ControlType.Button && r.Width < r.Height * 1.3 && (size == 0 || r.Height < size)) size = r.Height; }
        if (size == 0) size = row[0].Cached.BoundingRectangle.Height;
        double end = -1e9; AutomationElement last = null; bool found = false;
        for (int i = 0; i <= row.Count; i++) {
          double left = i < row.Count ? row[i].Cached.BoundingRectangle.Left : Math.Max(q.Right, end);
          if (last != null && left - end >= size * 1.3) { found = true; free = left - end; break; }
          if (i < row.Count && row[i].Cached.BoundingRectangle.Right > end) { last = row[i]; end = last.Cached.BoundingRectangle.Right; }
        }
        var a = (found ? last : row[0]).Cached.BoundingRectangle; mid = 0; int n = 0; foreach (var b in row) if (b.Cached.ControlType == ControlType.Button) { var r = b.Cached.BoundingRectangle; mid += r.Top + r.Height / 2; n++; } mid /= Math.Max(1, n);
        full = !found; high = size; room = found ? free : 0; band = new Rect(q.Left - 40, mid - size, q.Width + 140, size * 2); above = new Rect(q.Left, q.Top - size * 1.6, size, size); drop = mid - (a.Top + a.Height / 2); perm = found ? last : row[0]; Perm = a;
        rects = row.ConvertAll(delegate(AutomationElement b) { return b.Cached.BoundingRectangle; }).ToArray(); var over = Cover(a); Tell(over == Found.Row ? Shape(false) : new Seen { What = over }); return true;
      } catch { return false; }
    }
    public const double Tall = 28, Wide = 72;
    public string Why = "";
    public bool Focused() {
      var h = Foreground(); if (h == IntPtr.Zero) { Why = "Orca is not in front"; return false; }
      try { var b = Box; if (b != null && Near(b, place) && b.Current.HasKeyboardFocus) return true; } catch { }
      // Not the box we know: is the one that has the keyboard the current message box?
      try { var f = AutomationElement.FocusedElement; if (f != null && Near(f, place)) { lock (gate) Box = f; return true; } Why = "the keyboard is in " + (f == null ? "nothing" : f.Current.ControlType.ProgrammaticName); } catch (Exception e) { Why = e.GetType().Name; }
      return false;
    }
    public bool Focus() {
      if (Focused()) return true; var h = Foreground(); if (h == IntPtr.Zero) return false;
      for (int n = 0; n < 2; n++) {
        var b = Box; if (n > 0 || b == null || !Near(b, place)) { Find(h); b = Box; } if (b == null) { Why = "no message box found"; continue; }
        try { b.SetFocus(); } catch (Exception e) { Why = "SetFocus: " + e.GetType().Name; continue; }
        for (int i = 0; i < 20 && !Focused(); i++) Thread.Sleep(20); if (!Focused()) continue;
        Keys.Chord(0x11, 0x23); return true;   // Ctrl+End: go on after what is already there
      } return false;
    }
    public void Edit(int back, string add) { Keys.Edit(back, add); }
    // The text in the box; an empty box reports its grey hint as text, so that counts as nothing.
    public string Value() {
      var b = Box; if (b == null) return null; object p;
      try {
        string v; if (b.TryGetCurrentPattern(ValuePattern.Pattern, out p)) v = ((ValuePattern)p).Current.Value; else if (b.TryGetCurrentPattern(TextPattern.Pattern, out p)) v = ((TextPattern)p).DocumentRange.GetText(-1); else return null;
        v = v.Replace('\u00A0', ' ').Replace("\u200B", "").Replace("\uFEFF", ""); var t = v.Trim(); if (t.Length == 0) return "";
        if (t == b.Current.Name.Trim()) return "";
        if (t.IndexOf('\n') < 0 && b.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, "ProseMirror-trailingBreak")) != null) return "";   // a suggestion shown as hint
        return v;
      } catch { } return null;
    }
  }

  static class Keys {
    static N.INPUT K(ushort vk, ushort scan, uint fl) { var i = new N.INPUT(); i.type = 1; i.ki.vk = vk; i.ki.scan = scan; i.ki.flags = fl; return i; }
    static void Send(List<N.INPUT> l) { if (l.Count > 0) N.SendInput(l.Count, l.ToArray(), Marshal.SizeOf(typeof(N.INPUT))); }
    public static void Chord(ushort mod, ushort vk) { uint ext = vk >= 0x21 && vk <= 0x28 ? 1u : 0u; Send(new List<N.INPUT> { K(mod, 0, 0), K(vk, 0, ext), K(vk, 0, ext | 2), K(mod, 0, 2) }); }
    public static void Enter() { Send(new List<N.INPUT> { K(13, 0x1C, 0), K(13, 0x1C, 2) }); }
    public static void Edit(int back, string add) {
      var l = new List<N.INPUT>(); for (int i = 0; i < back; i++) { l.Add(K(8, 0, 0)); l.Add(K(8, 0, 2)); }
      foreach (var c in add) { l.Add(K(0, c, 4)); l.Add(K(0, c, 4 | 2)); } Send(l);
    }
  }

  // Keeps the words in the box equal to what was heard so far, touching only its own words.
  class Typist {
    readonly IBox t; string own = "", lead = ""; bool started; public bool Frozen, Gone; public Typist(IBox t) { this.t = t; }
    static string Norm(string s) { return s == null ? null : System.Text.RegularExpressions.Regex.Replace(s, "\\s+", " ").Trim(); }
    public string Own { get { return own; } }
    // True when the box now shows the text; false = the box is not in front, try again later.
    public bool Update(string text) {
      if (text == own) return true; if (Gone) return true; if (!t.Focused()) return false;
      if (!started) { var v = t.Value(); lead = !string.IsNullOrEmpty(v) && Norm(v).Length > 0 && !char.IsWhiteSpace(v[v.Length - 1]) ? " " : ""; started = true; if (lead.Length > 0) t.Edit(0, lead); }
      Watch(); if (Gone) return true;
      int k = 0; while (k < own.Length && k < text.Length && own[k] == text[k]) k++;
      if (Frozen) { if (text.Length > own.Length) { t.Edit(0, text.Substring(own.Length)); own = text; } return true; }   // you typed in between: only add
      t.Edit(own.Length - k, text.Substring(k)); own = text; return true;
    }
    // Did you send the message or change my words meanwhile?
    public void Watch() {
      if (own.Length == 0 || Gone) return; var v = Norm(t.Value()); if (v == null) return;
      if (v.IndexOf(Norm(own), StringComparison.Ordinal) >= 0) return;
      for (int i = 0; i < 8; i++) { Thread.Sleep(40); v = Norm(t.Value()); if (v == null || v.IndexOf(Norm(own), StringComparison.Ordinal) >= 0) return; }
      // Neither the start nor the end of my words is left: the message was sent (or the chat changed).
      var o = Norm(own); int n = Math.Min(8, o.Length); if (v.Length == 0 || (v.IndexOf(o.Substring(0, n), StringComparison.Ordinal) < 0 && v.IndexOf(o.Substring(o.Length - n), StringComparison.Ordinal) < 0)) Gone = true; else Frozen = true;
    }
    public void Undo() { if (own.Length > 0 && !Frozen && !Gone && t.Focused()) { Watch(); if (!Frozen && !Gone) t.Edit(own.Length + lead.Length, ""); } own = ""; }
  }
}
