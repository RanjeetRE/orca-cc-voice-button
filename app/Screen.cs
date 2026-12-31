using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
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
  // "gone" = the button it hangs on is no longer drawn on the screen. A blink of Orca's buttons is let pass; after a quarter
  // of a second ours goes too, and it is back with the first look that finds the row again.
  class Steady {
    Rect cur = Rect.Empty, was = Rect.Empty; bool text; DateTime since = DateTime.MaxValue, left = DateTime.MaxValue, odd = DateTime.MaxValue, calm = DateTime.MinValue; public bool Faded;
    static bool Same(Rect a, Rect b) { return a.IsEmpty || b.IsEmpty ? a.IsEmpty == b.IsEmpty : Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1 && Math.Abs(a.Width - b.Width) <= 1 && Math.Abs(a.Height - b.Height) <= 1; }
    static bool Hits(Rect a, Rect[] row) { if (!a.IsEmpty) foreach (var b in row) { var c = Rect.Intersect(a, b); if (!c.IsEmpty && c.Width > 2 && c.Height > 2) return true; } return false; }
    // Not sure for a moment: fade, do not blink. Full again only after a quiet quarter of a second, so it changes once.
    void Doubt(bool yes, DateTime now) {
      if (yes) { if (odd == DateTime.MaxValue) odd = now; calm = DateTime.MaxValue; if ((now - odd).TotalMilliseconds >= 120) Faded = true; }
      else { odd = DateTime.MaxValue; if (calm == DateTime.MaxValue) calm = now; if (Faded && (now - calm).TotalMilliseconds >= 250) Faded = false; }
    }
    public Rect Next(Seen g, DateTime now, bool front, bool busy, bool gone, out bool withText) {
      if (!front || g == null) { cur = Rect.Empty; since = left = odd = DateTime.MaxValue; Faded = false; withText = false; return cur; }
      if (cur.IsEmpty || (!gone && g.What == Found.Row && Same(g.Mic, cur))) left = DateTime.MaxValue; else if (gone && left == DateTime.MaxValue) left = now;
      if (left != DateTime.MaxValue && !busy && g.What != Found.Row && (now - left).TotalMilliseconds >= 250) { was = cur; cur = Rect.Empty; }
      if (g.What != Found.Row) {
        if (since == DateTime.MaxValue) since = now; double wait = g.What == Found.Menu ? 120 : g.What == Found.Unsure ? 900 : 700;
        if ((now - since).TotalMilliseconds >= wait && (g.What != Found.Nothing || g.Times >= 3)) cur = Rect.Empty;
        Doubt(true, now); withText = text; return cur;
      }
      since = DateTime.MaxValue; var want = g.Full ? (busy ? g.Above : Rect.Empty) : g.Mic; bool t = g.Text && !g.Full;
      if (!Same(want, cur) || t != text) { 
        // Still a free spot in the same row? Then there is no hurry: wait a second and a half, buttons may still be coming.
        double wait = !cur.IsEmpty && g.Band.Contains(cur) && left == DateTime.MaxValue ? 1500 : 300;
        if (g.Follow || Hits(cur, g.Row) || (cur.IsEmpty && !was.IsEmpty && Same(want, was)) || (g.Times >= 2 && (now - g.First).TotalMilliseconds >= wait)) { cur = want; text = t; was = Rect.Empty; } }
      Doubt(!Same(want, cur), now); withText = text; return cur;
    }
  }

  // A small picture of one button on the screen, kept only as "which spots are drawn on", to see whether that button is still there.
  // Orca's own list of its buttons is late or empty while it rebuilds a chat; the screen is not.
  class Drawn {
    int[] pic; readonly List<int> ink = new List<int>(); public Rect At = Rect.Empty;
    static int Off(int a, int b) { return Math.Max(Math.Abs((a & 255) - (b & 255)), Math.Max(Math.Abs((a >> 8 & 255) - (b >> 8 & 255)), Math.Abs((a >> 16 & 255) - (b >> 16 & 255)))); }
    static int[] Shot(Rect r) {
      int w = Math.Min(200, (int)r.Width), h = Math.Min(60, (int)r.Height); if (w < 4 || h < 4) return null; IntPtr screen = N.GetDC(IntPtr.Zero), dc = N.CreateCompatibleDC(screen), bmp = N.CreateCompatibleBitmap(screen, w, h);
      try { var old = N.SelectObject(dc, bmp); bool ok = N.BitBlt(dc, 0, 0, w, h, screen, (int)r.X, (int)r.Y, 0xCC0020); N.SelectObject(dc, old); var bits = new int[w * h]; return ok && N.GetDIBits(dc, bmp, 0, h, bits, new[] { 40, w, -h, 1 | 32 << 16, 0, 0, 0, 0, 0, 0, 0 }, 0) == h ? bits : null; }
      finally { N.DeleteObject(bmp); N.DeleteDC(dc); N.ReleaseDC(IntPtr.Zero, screen); }
    }
    protected virtual int[] Take(Rect r) { return Shot(r); }
    // Remember how it looks now. The most common colour is the paper, what stands out from it is the ink.
    public bool Keep(Rect r) {
      var p = Take(r); if (p == null) return false; var n = new Dictionary<int, int>(); int paper = 0, best = 0; foreach (var c in p) { int k; n.TryGetValue(c, out k); n[c] = ++k; if (k > best) { best = k; paper = c; } }
      var l = new List<int>(); for (int i = 0; i < p.Length; i++) if (Off(p[i], paper) > 40) l.Add(i); if (l.Count < 12) return false; pic = p; ink.Clear(); ink.AddRange(l); At = r; return true;
    }
    // Most of the ink has another colour now: something else, or nothing, is drawn there.
    public bool Gone() { if (At.IsEmpty) return false; var p = Take(At); if (p == null || p.Length != pic.Length) return false; int same = 0; foreach (var i in ink) if (Off(p[i], pic[i]) <= 40) same++; return same * 2 < ink.Count; }
    public void Forget() { At = Rect.Empty; }
  }

  interface IBox { bool Focused(); string Value(); void Edit(int back, string add); void Move(int by); void End(); bool CanPut(); void Put(string all); bool Awake(); bool Same(); void Adopt(); }

  class Target : IBox {
    readonly string app; public volatile bool Front; Rect place = Rect.Empty; public Rect Perm { get { return place; } set { place = value; } } public AutomationElement Box; Thing perm; IntPtr hwnd; public IntPtr Window { get { return hwnd; } } readonly object gate = new object(); DateTime lastFind = DateTime.MinValue;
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
    // While you talk and work in another window: is our place in Orca still in sight?
    public volatile bool Busy, Shown;
    bool Uncovered() {
      try {
        if (perm == null || hwnd == IntPtr.Zero || !N.IsWindow(hwnd) || N.IsIconic(hwnd)) return false; var c = perm.Again(); var r = c.At; c.Free(); if (!Ok(r)) return false; if (r != place && Last != null && Last.What == Found.Row) { Perm = r; Tell(Shape(true)); }
        var at = new N.POINT { X = (int)(r.X + r.Width / 2), Y = (int)(r.Y + r.Height / 2) }; return N.GetAncestor(N.WindowFromPoint(at), 2) == hwnd;
      } catch { return false; }
    }
    // Is Orca in front at this very moment? Refresh knows it only a little later.
    public bool Here { get { var h = N.GetForegroundWindow(); return Front && h != IntPtr.Zero && h == hwnd; } }
    // Between two looks: is the button we hang on still drawn? If not, look again now.
    protected Drawn drawn = new Drawn(); public volatile bool Gone; Rect seenAt = Rect.Empty; DateTime went = DateTime.MinValue;
    public bool Watch() {
      if (!Front) return false; N.RECT w; if (drawn.At != place || !N.GetWindowRect(hwnd, out w) || seenAt != new Rect(w.L, w.T, Math.Max(0, w.R - w.L), Math.Max(0, w.B - w.T))) { Gone = false; return false; }
      bool g = drawn.Gone(), news = g && !Gone; Gone = g; if (news) { went = DateTime.UtcNow; nextLook = DateTime.MinValue; } return news;
    }
    void Remember() { var g = Last; if (Gone && (DateTime.UtcNow - went).TotalMilliseconds < 700) return; if (g != null && g.What == Found.Row && g.Times >= 2 && perm != null && !place.IsEmpty && drawn.Keep(place)) { seenAt = g.Window; Gone = false; } }
    // Called a few times a second from a background thread.
    public void Refresh() {
      var h = Foreground(); Front = h != IntPtr.Zero && !N.IsIconic(h); if (!Front) { Shown = Busy && Uncovered(); return; }
      if (toEnd && Focused()) End();   // back from another window: the cursor belongs behind the words that came meanwhile
      var now = DateTime.UtcNow; bool alive = false;
      if (h == hwnd && perm != null && Box != null) try {
        var c = perm.Again(); var r = c.At; c.Free(); alive = Ok(r) && !c.Hidden && Near(Box, r);
        if (alive) { bool moved = r != place; var over = Cover(r); if (over != Found.Row) Tell(new Seen { What = over }); else if (moved || Last == null || Last.What != Found.Row) { Perm = r; Tell(Shape(moved)); } if (moved) look = 0; }
      } catch { alive = false; }
      if (h == hwnd && alive && now < nextLook) return;
      if (h == hwnd && !alive && Gone && Last != null && Last.What == Found.Row) Tell(new Seen { What = Found.Unsure });   // gone for Orca and for the eye; the search below takes a while
      if ((now - lastFind).TotalMilliseconds < 110) return; lastFind = now;
      var was = Last; bool lost = h != hwnd || !alive; hwnd = h; if (lost || !Settle()) Find(h);
      look = was != null && Last != null && was.What == Last.What && was.Mic == Last.Mic ? Math.Min(look + 1, Looks.Length - 1) : 0; nextLook = DateTime.UtcNow.AddMilliseconds(Looks[look]); Remember();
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
      var seen = new List<Thing>(); try {
        var top = Thing.Point(r.X + r.Width / 2, r.Y + r.Height / 2); var e = top; for (int i = 0; i < 4 && e != null; i++) { seen.Add(e); if (e.Is(perm)) return Found.Row; e = i < 3 ? e.Parent() : null; }
        var q = top.At; if (Math.Abs(q.X - r.X) < 5 && Math.Abs(q.Y - r.Y) < 5 && Math.Abs(q.Width - r.Width) < 9) return Found.Row;   // the same button, made anew
        return Ok(q) && q.Contains(Box.Current.BoundingRectangle) ? Found.Unsure : Found.Menu;
      } catch { return Found.Unsure; } finally { Thing.Free(seen, null); }
    }
    static readonly IWhat Things = Thing.Of(Thing.Button, Thing.ComboBox, Thing.CheckBox, Thing.SplitButton, Thing.MenuItem, Thing.Link, Thing.Text, Thing.Image), Edits = Thing.Of(Thing.Edit);
    Thing area;   // the part of the window that holds the message box and its row of buttons

    // The whole window: which message box is it? The one with the keyboard, or else the first with buttons under it.
    void Find(IntPtr h) {
      Thing box = null, holder = null; var seen = new List<Thing>();
      try {
        var top = Thing.Window(h); seen.Add(top); var edits = top.All(Edits); seen.AddRange(edits);
        var l = new List<Thing>(); foreach (var e in edits) if (!e.Hidden && Ok(e.At) && e.Class.IndexOf("ProseMirror") >= 0) { if (e.HasKeys) l.Insert(0, e); else l.Add(e); }
        foreach (var e in l) { var p = e; for (int up = 0; up < 5 && box == null; up++) { p = p.Parent(); if (p == null) break; seen.Add(p); var row = Row(p, e.At); Thing.Free(row, null); if (row.Count >= 3) { box = e; holder = p; } } if (box != null) break; }
      } catch { }
      var b = box == null ? null : ForTyping(h, box);
      lock (gate) { area = b == null ? null : holder; Box = b; } if (b == null || !Settle()) { perm = null; Tell(new Seen { What = Found.Nothing }); }
      Thing.Free(seen, holder);
    }
    // Typing uses the older interface. It is asked for the box only when that is a new one, because every such search keeps some memory.
    AutomationElement ForTyping(IntPtr h, Thing box) {
      var now = Box; try { if (now != null && box.Is(now.GetRuntimeId()) && Ok(now.Current.BoundingRectangle)) return now; } catch { }
      try { foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit))) if (box.Is(e.GetRuntimeId())) return e; } catch { }
      return null;
    }
    // Everything that stands in the row under the box, from left to right.
    static List<Thing> Row(Thing holder, Rect q) {
      var all = holder.All(Things); var row = new List<Thing>();
      double top = 0, bottom = 0; foreach (var b in all) { var r = b.At; if (b.Kind == Thing.Button && !b.Hidden && Ok(r) && r.Top > q.Bottom - 20 && r.Top < q.Bottom + 40 && r.Left > q.Left - 30 && r.Right < q.Right + 90 && (bottom == 0 || r.Top < top)) { top = r.Top; bottom = r.Bottom; } }
      foreach (var b in all) { var r = b.At; double both = Math.Min(r.Bottom, bottom) - Math.Max(r.Top, top); if (bottom != 0 && !b.Hidden && Ok(r) && r.Width <= q.Width * 0.7 && r.Left >= q.Left - 30 && r.Right <= q.Right + 90 && both > Math.Min(r.Height, bottom - top) * 0.4) row.Add(b); else b.Free(); }
      row.Sort(delegate(Thing x, Thing y) { return x.At.Left.CompareTo(y.At.Left); }); return row;
    }
    // Our place is the first free spot in that row, after the group at the left. It hangs on the thing left of it and moves along with it.
    bool Settle() {
      List<Thing> row = null; Thing me = null; try {
        var q = Box.Current.BoundingRectangle; if (!Ok(q)) return false; row = Row(area, q); if (row.Count < 3) return false;
        double size = 0, mid = 0, free = 0; foreach (var b in row) { var r = b.At; if (b.Kind == Thing.Button && r.Width < r.Height * 1.3 && (size == 0 || r.Height < size)) size = r.Height; }
        if (size == 0) size = row[0].At.Height;
        double end = -1e9; Thing last = null; bool found = false;
        for (int i = 0; i <= row.Count; i++) {
          double left = i < row.Count ? row[i].At.Left : Math.Max(q.Right, end);
          if (last != null && left - end >= size * 1.3) { found = true; free = left - end; break; }
          if (i < row.Count && row[i].At.Right > end) { last = row[i]; end = last.At.Right; }
        }
        var a = (found ? last : row[0]).At; mid = 0; int n = 0; foreach (var b in row) if (b.Kind == Thing.Button) { var r = b.At; mid += r.Top + r.Height / 2; n++; } mid /= Math.Max(1, n);
        full = !found; high = size; room = found ? free : 0; band = new Rect(q.Left - 40, mid - size, q.Width + 140, size * 2); above = new Rect(q.Left, q.Top - size * 1.6, size, size); drop = mid - (a.Top + a.Height / 2); me = found ? last : row[0]; if (me.Is(perm)) me = perm; perm = me; Perm = a;
        rects = row.ConvertAll(delegate(Thing b) { return b.At; }).ToArray(); var over = Cover(a); Tell(over == Found.Row ? Shape(false) : new Seen { What = over }); return true;
      } catch { return false; } finally { if (row != null) Thing.Free(row, me); }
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
    public void Edit(int back, string add) { if (toEnd) End(); Keys.Edit(back, add); }
    public void Move(int by) { Keys.Move(by); }
    public void End() { toEnd = false; Keys.Chord(0x11, 0x23); }
    // Orca is behind another window, so keys would go there. Windows' accessibility interface can set the text of the box
    // all the same, without touching the keyboard, the front window or the clipboard. It sets the whole text at once.
    Accessibility.IAccessible hand; AutomationElement mine; volatile bool toEnd;
    public bool Awake() { return Foreground() != IntPtr.Zero; }
    public bool Same() { var b = Box; try { return mine != null && b != null && Automation.Compare(mine, b); } catch { return false; } }
    public void Adopt() {
      hand = null; mine = Box; try {
        var r = mine.Current.BoundingRectangle; var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        for (var c = IntPtr.Zero; (c = N.FindWindowExW(hwnd, c, "Chrome_RenderWidgetHostHWND", null)) != IntPtr.Zero; ) {
          object o; N.AccessibleObjectFromWindow(c, 0xFFFFFFFC, ref iid, out o); var a = o as Accessibility.IAccessible; for (int i = 0; i < 8 && a != null; i++) { var b = a.accFocus as Accessibility.IAccessible; if (b == null) break; a = b; }
          if (a == null) continue; int x, y, w, h; a.accLocation(out x, out y, out w, out h, 0); if (Convert.ToInt32(a.get_accRole(0)) == 42 && Math.Abs(x - r.X) < 3 && Math.Abs(y - r.Y) < 3 && Math.Abs(w - r.Width) < 3) { hand = a; return; }
        }
      } catch { }
    }
    // Only for plain text in one paragraph: files, mentions or several lines would not survive it.
    public bool CanPut() {
      if (hand == null || !Same()) return false; try { var v = Value(); if (v == null || v.Trim('\n').IndexOf('\n') >= 0) return false; foreach (AutomationElement e in mine.FindAll(TreeScope.Children, System.Windows.Automation.Condition.TrueCondition)) if (e.Current.ControlType != ControlType.Text) return false; return true; } catch { return false; }
    }
    public void Put(string all) {
      hand.set_accValue(0, all); toEnd = true; bool here = Focused(); if (here) { Thread.Sleep(30); End(); return; }
      // The cursor may only move when the box is the field that has it; else your typing elsewhere in Orca would jump here.
      try { Thread.Sleep(30); object q; if (mine.Current.HasKeyboardFocus && mine.TryGetCurrentPattern(TextPattern.Pattern, out q)) { var r = ((TextPattern)q).DocumentRange.Clone(); r.MoveEndpointByRange(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start, r, System.Windows.Automation.Text.TextPatternRangeEndpoint.End); r.Select(); } } catch { }
    }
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
    public static void Move(int by) { var l = new List<N.INPUT>(); ushort k = (ushort)(by < 0 ? 0x25 : 0x27); for (int i = Math.Abs(by); i > 0; i--) { l.Add(K(k, 0, 1)); l.Add(K(k, 0, 3)); } Send(l); }
    public static void Edit(int back, string add) {
      var l = new List<N.INPUT>(); for (int i = 0; i < back; i++) { l.Add(K(8, 0, 0)); l.Add(K(8, 0, 2)); }
      foreach (var c in add) { l.Add(K(0, c, 4)); l.Add(K(0, c, 4 | 2)); } Send(l);
    }
  }

  // Keeps the words in the box equal to what was heard so far, touching only its own words.
  class Typist {
    public const int Near = 120; const int Part = 150;   // how many letters a correction may go back while you speak; how many go into the box at once
    readonly IBox t; string own = "", lead = "", start = "", was = "", goal = ""; bool started, doubt, broken, blind; string all = ""; public int Puts; int recent, tries; public int Tick = 40; DateTime odd = DateTime.MinValue, held = DateTime.MinValue; public bool Frozen, Gone, Bad; public int Holds, Longest, Back; public Typist(IBox t) { this.t = t; }
    static string Norm(string s) { return s == null ? null : Regex.Replace(s, "\\s+", " ").Trim(); }
    static string Letters(string s) { var b = new StringBuilder(s.Length); foreach (var c in s) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
    static int Same(string a, string b) { int k = 0; while (k < a.Length && k < b.Length && a[k] == b[k]) k++; return k; }
    public string Own { get { return own; } }

    // While you speak. At every pause Claude takes the words it is not sure of off its screen and puts them back a moment later.
    // Your words stay where they are; only new words, and small corrections near the end, go into the box.
    public void Live(string text) {
      if (text.Length == 0 || Gone || broken) return; bool sure = true; var next = own.Length == 0 ? text : Frozen ? (Fewer(own, text) ? own : text) : Follow(own, text, out sure); var now = DateTime.UtcNow;
      if (sure) odd = DateTime.MinValue; else { if (odd == DateTime.MinValue) odd = now; if ((now - odd).TotalMilliseconds < 1500) next = own; }
      if (next == own && text.Length < own.Length) { if (held == DateTime.MinValue) { held = now; Holds++; } Longest = Math.Max(Longest, (int)(now - held).TotalMilliseconds); } else held = DateTime.MinValue;
      if (next != own) Update(next);
    }
    // What the box should show, going from the words that are in it to the ones Claude shows now. Not sure = wait and see if it stays like that.
    public static string Follow(string own, string text, out bool sure) {
      sure = true; int k = Same(own, text); if (k == own.Length) return text;
      if (Fewer(own, text)) return own;
      if (own.Length - k <= Near) { sure = text.Length >= own.Length - 15; return text; }
      // Something far back changed (a comma, a capital). Leave it for the end and only add what is new after the last three words both have.
      var a = Regex.Matches(own, "\\S+"); var b = Regex.Matches(text, "\\S+"); Func<Match, string> w = delegate(Match m) { return Letters(m.Value); };
      for (int i = a.Count - 1; i >= 2 && own.Length - a[i].Index - a[i].Length <= Near; i--)
        for (int d = 0; d <= 60; d++) { int j = i + (d % 2 == 0 ? d / 2 : -(d + 1) / 2); if (j < 2 || j >= b.Count || w(a[i]) != w(b[j]) || w(a[i - 1]) != w(b[j - 1]) || w(a[i - 2]) != w(b[j - 2])) continue; int e = a[i].Index + a[i].Length, f = b[j].Index + b[j].Length; if (j == b.Count - 1) return own; var next = own.Substring(0, e) + text.Substring(f); sure = next.Length >= own.Length - 15; return next; }
      sure = false; return text;
    }

    // The same words as before, or only the first part of them.
    public static bool Fewer(string before, string now) { return Letters(before).StartsWith(Letters(now), StringComparison.Ordinal); }
    // For sending: your words as you saw them, letter by letter, not Claude's tidied version. Only the last ones, that were not on its screen yet, are added.
    public static string AsSaid(string live, string last) {
      string x = Letters(live), y = Letters(last); if (x.Length == 0) return last; if (x.StartsWith(y, StringComparison.Ordinal)) return live;
      if (y.StartsWith(x, StringComparison.Ordinal)) { int p = 0, n = 0; while (n < x.Length) if (char.IsLetterOrDigit(last[p++])) n++; return Join(live, live.Length, last, p); }
      var a = Regex.Matches(live, "\\S+"); var b = Regex.Matches(last, "\\S+");
      for (int need = Math.Min(3, a.Count); need > 1; need--)   // the last place where both have the same three words, else two that are there only once
        for (int i = a.Count - 1; i >= need - 1 && i > a.Count - (need == 3 ? 40 : 4); i--) for (int d = 0; d <= 120; d++) {
          int j = i + (d % 2 == 0 ? d / 2 : -(d + 1) / 2); if (j < need - 1 || j >= b.Count) continue; bool same = Letters(a[i].Value).Length > 0; for (int q = 0; q < need && same; q++) same = Letters(a[i - q].Value) == Letters(b[j - q].Value);
          if (same && need < 3 && Regex.Matches(" " + Words(last) + " ", "(?= " + Words(live.Substring(a[i - need + 1].Index, a[i].Index + a[i].Length - a[i - need + 1].Index)) + " )").Count > 1) same = false;
          if (same) return Join(live, a[i].Index + a[i].Length, last, b[j].Index + b[j].Length);
        }
      return y.Length <= x.Length && b.Count > 0 && Letters(a[a.Count - 1].Value) == Letters(b[b.Count - 1].Value) ? live : last;   // hardly anything in common: rather reworded than a word lost
    }
    static string Words(string s) { return Regex.Replace(Regex.Replace(s.ToLowerInvariant(), "[^\\w\\s]|_", ""), "\\s+", " ").Trim(); }
    static string Join(string live, int to, string last, int from) {
      var more = last.Substring(from); if (Letters(more).Length == 0) return live.Substring(0, to); int e = to; while (e > 0 && !char.IsLetterOrDigit(live[e - 1])) e--; int f = from; while (f > 0 && !char.IsLetterOrDigit(last[f - 1])) f--; return live.Substring(0, e) + last.Substring(f);
    }
    // The words that come after the ones already in the box. Rather a word twice than a word lost.
    public static string New(string had, string text) {
      if (text.StartsWith(had, StringComparison.Ordinal)) return text.Substring(had.Length); if (Fewer(had, text)) return "";
      var a = Regex.Matches(had, "\\S+"); var b = Regex.Matches(text, "\\S+");
      for (int i = a.Count - 1; i >= 2 && i > a.Count - 40; i--) for (int d = 0; d <= 60; d++) { int j = i + (d % 2 == 0 ? d / 2 : -(d + 1) / 2); if (j < 2 || j >= b.Count) continue; bool same = true; for (int q = 0; q < 3 && same; q++) same = Letters(a[i - q].Value) == Letters(b[j - q].Value); if (same) { int e = b[j].Index + b[j].Length; if (char.IsLetterOrDigit(a[i].Value[a[i].Length - 1])) while (e > b[j].Index && !char.IsLetterOrDigit(text[e - 1])) e--; return text.Substring(e); } }
      return b.Count > a.Count ? text.Substring(b[Math.Max(0, a.Count - 1)].Index) : "";
    }

    // The end: the box must show the exact text, whatever happened on the way. False = Orca is not in front, try again later.
    public bool Finish(string text) {
      if (!Update(text)) return false; if (Gone || Frozen) return true;
      if (blind && !t.Awake()) return true; var v = Still(Norm(text)); if (v == null || Norm(v).IndexOf(Norm(text), StringComparison.Ordinal) >= 0) { broken = false; return true; }
      if (!v.StartsWith(start, StringComparison.Ordinal) || tries >= 4) { Bad = true; return true; }
      tries++; if (Whole(start + lead + text)) return blind; if (!t.Focused()) { tries--; return false; } t.End(); int n = v.Length - start.Length; while (n > 0) { if (!t.Focused()) return false; int p = Math.Min(Part, n); t.Edit(p, ""); n -= p; Rest(p); }   // some of my keys went elsewhere: write my part again
      for (int i = 0; i < (lead + text).Length; i += Part) { if (!t.Focused()) return false; var p = (lead + text).Substring(i, Math.Min(Part, (lead + text).Length - i)); t.Edit(0, p); Rest(p.Length); }
      return false;   // look once more
    }
    // The box is another one now, or empty because the message was sent. What it had is done; the words after that go on in a new piece.
    string done = "";
    public void Next() { done = done.Length > 0 && own.Length > 0 ? done + " " + own : done + own; own = lead = start = was = goal = all = ""; Gone = Frozen = started = doubt = broken = blind = false; recent = tries = 0; t.Adopt(); }
    public string Rest(string text) { if (done.Length == 0) return text; var r = New(done, text).TrimStart(' ', ',', '.', '?', '!'); return Letters(r).Length == 0 ? "" : r; }
    // The whole text at once. While Orca is out of sight it takes the text but does not show it to us, so then we go by what we gave it.
    bool Whole(string text) {
      if (!t.CanPut()) return false; t.Put(text); all = text; Puts++; var o = Norm(text); for (int i = 0; i < 10; i++) { if (Norm(t.Value() ?? "").IndexOf(o, StringComparison.Ordinal) >= 0) { blind = false; recent = 0; return true; } Thread.Sleep(Tick); } blind = true; recent = 500; return true;
    }

    // True when the box now shows exactly this text; false = the box is not in front, try again later.
    public bool Update(string text) {
      if (text == own && !doubt) return true; if (Gone) return true; bool here = t.Focused(); if (!here && !t.CanPut()) return false;
      if (!started) { var v = t.Value(); lead = !string.IsNullOrEmpty(v) && Norm(v).Length > 0 && !char.IsWhiteSpace(v[v.Length - 1]) ? " " : ""; started = true; start = v ?? ""; if (lead.Length > 0 && here) t.Edit(0, lead); }
      Watch(); if (Gone) return true;
      if (!here) { if (Frozen) { var plus = New(own, text); if (Letters(plus).Length > 0 && !Whole((blind ? all : t.Value() ?? all) + plus)) return false; } else if (!Whole(start + lead + text)) return false; own = text; return true; }
      if (Frozen) { var more = New(own, text); for (int i = 0; i < more.Length; i += Part) { if (!t.Focused()) return false; int m = Math.Min(Part, more.Length - i); t.Edit(0, more.Substring(i, m)); own = text.Substring(0, text.Length - more.Length + i + m); Rest(m); } own = text; return true; }   // you typed in between: only add
      was = own; goal = text; int k = Same(own, text), back = own.Length - k; Back = Math.Max(Back, back);
      if (back > Near && Whole(start + lead + text)) { own = text; return true; } if (back > Near) { var c = Changes(own, text); if (c != null) return InPlace(c, text); }
      while (own.Length > k) { if (!t.Focused()) return false; int n = Math.Min(Part, own.Length - k); t.Edit(n, ""); own = own.Substring(0, own.Length - n); Rest(n); if (!t.Focused()) { doubt = true; return false; } }
      while (own.Length < text.Length) { if (!t.Focused()) return false; var p = text.Substring(own.Length, Math.Min(Part, text.Length - own.Length)); t.Edit(0, p); own += p; Rest(p.Length); if (!t.Focused()) { doubt = true; return false; } }
      return true;
    }
    void Rest(int n) { recent += n; if (n >= Part) Thread.Sleep(20); }   // recent = keys that may not have arrived yet
    struct Change { public int At, Out; public string In; }
    // Word by word, what differs. Null = too much, or letters where one step of the arrow key is not one letter.
    static List<Change> Changes(string a, string b) {
      foreach (var s in new[] { a, b }) foreach (var c in s) if (c < 32 || (c > 0x2FF && (c < 0x2010 || c > 0x2027))) return null;
      var x = Regex.Matches(a, "\\s+|\\w+|[^\\w\\s]"); var y = Regex.Matches(b, "\\s+|\\w+|[^\\w\\s]"); int p = 0, q = 0; while (p < x.Count && p < y.Count && x[p].Value == y[p].Value) p++; while (q < x.Count - p && q < y.Count - p && x[x.Count - 1 - q].Value == y[y.Count - 1 - q].Value) q++;
      int n = x.Count - p - q, m = y.Count - p - q; if ((long)n * m > 15000000) return null; var g = new ushort[n + 1, m + 1]; var xs = new string[n]; var ys = new string[m]; for (int i = 0; i < n; i++) xs[i] = x[p + i].Value; for (int j = 0; j < m; j++) ys[j] = y[p + j].Value;
      for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--) g[i, j] = xs[i] == ys[j] ? (ushort)(g[i + 1, j + 1] + 1) : Math.Max(g[i + 1, j], g[i, j + 1]);
      var l = new List<Change>(); int u = 0, v = 0, at = 0, moved = 0; for (int i = 0; i < p; i++) at += x[i].Length;
      while (u < n || v < m) {
        if (u < n && v < m && xs[u] == ys[v]) { at += xs[u].Length; u++; v++; continue; }
        var c = new Change { At = at }; var add = new StringBuilder(); while ((u < n || v < m) && !(u < n && v < m && xs[u] == ys[v])) { if (v >= m || (u < n && g[u + 1, v] >= g[u, v + 1])) { c.Out += xs[u].Length; at += xs[u].Length; u++; } else { add.Append(ys[v]); v++; } }
        c.In = add.ToString(); moved += c.Out + c.In.Length; l.Add(c);
      }
      return moved > a.Length / 2 ? null : l;
    }
    // Corrections far back: walk there with the arrow keys and change only those words, so nothing you said disappears from view.
    bool InPlace(List<Change> c, string text) {
      int at = own.Length; own = text; broken = true;   // when you leave Orca halfway, Finish sees that the text is not right yet
      for (int i = c.Count - 1; i >= 0; i--) { if (!Walk(c[i].At + c[i].Out - at) || !t.Focused()) return true; t.Edit(c[i].Out, c[i].In); Rest(c[i].Out + c[i].In.Length); at = c[i].At + c[i].In.Length; }
      if (Walk(text.Length - c[0].At - c[0].In.Length)) broken = false; return true;
    }
    bool Walk(int by) { while (by != 0) { if (!t.Focused()) return false; int n = Math.Max(-Part, Math.Min(Part, by)); t.Move(n); by -= n; recent += Math.Abs(n); if (Math.Abs(n) == Part) Thread.Sleep(10); } return true; }

    // My own letters may still be on their way: wait until the box shows these words, or stands still.
    string Still(string o) {
      var v = t.Value(); int still = 0, need = 8 + Math.Min(500, recent * 3 / 40); for (int i = 0; i < 1500 && still < need && v != null && Norm(v).IndexOf(o, StringComparison.Ordinal) < 0; i++) { Thread.Sleep(Tick); var w = t.Value(); still = w == v ? still + 1 : 0; v = w; }
      if (v != null && Norm(v).IndexOf(o, StringComparison.Ordinal) >= 0) recent = 0; return v;
    }
    // Did you send the message or change my words meanwhile? Only a box that stands still can tell: my own letters may still be on their way.
    public void Watch() {
      if (own.Length == 0 && !doubt || Gone || broken) return; if (blind) { if (!t.Awake()) return; blind = false; } if (recent > 0 && !t.Focused()) doubt = true;
      if (!doubt) { var o1 = Norm(own); var v1 = t.Value(); if (v1 == null) return; if (Norm(v1).IndexOf(o1, StringComparison.Ordinal) >= 0) { recent = 0; return; } }
      var o = Norm(own); var raw = Still(doubt ? Norm(start + lead + own) + "\n" : o); if (raw == null) return; var v = Norm(raw);
      // You went to another window just while I typed, so the last keys went there: go on from what did arrive.
      if (doubt) { doubt = false; recent = 0; if (raw.StartsWith(start, StringComparison.Ordinal)) { var mine = raw.Substring(start.Length); if (lead.Length > 0 && mine.StartsWith(lead)) mine = mine.Substring(lead.Length); if (own.StartsWith(mine, StringComparison.Ordinal) || was.StartsWith(mine, StringComparison.Ordinal) || goal.StartsWith(mine, StringComparison.Ordinal)) { own = mine; return; } } }
      if (v.IndexOf(o, StringComparison.Ordinal) >= 0) return;
      // Neither the start nor the end of my words is left: the message was sent (or the chat changed).
      int n = Math.Min(8, o.Length); if (v.Length == 0 || (v.IndexOf(o.Substring(0, n), StringComparison.Ordinal) < 0 && v.IndexOf(o.Substring(o.Length - n), StringComparison.Ordinal) < 0)) Gone = true; else Frozen = true;
    }
    public void Undo() { if (own.Length > 0 && !Frozen && !Gone && t.Focused()) { Watch(); if (!Frozen && !Gone) { int n = own.Length + lead.Length; while (n > 0 && t.Focused()) { int p = Math.Min(Part, n); t.Edit(p, ""); n -= p; if (p == Part) Thread.Sleep(20); } } } own = ""; }
  }
}
