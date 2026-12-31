// Checks that the mic finds a free spot whatever Orca draws in the row, and in whatever order.
// Uses a window far outside the screen that never takes the focus, so nothing is visible.
using System;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
namespace CCVoiceButton {
  class Box : TextBox { protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); } class Peer : TextBoxAutomationPeer { public Peer(TextBox t) : base(t) { } protected override string GetClassNameCore() { return "tiptap ProseMirror"; } } }
  class Here : Target { readonly IntPtr h; public Here(IntPtr h) : base("") { this.h = h; } protected override IntPtr Foreground() { return h; } protected override Found Cover(Rect r) { return Found.Row; } }
  static class PlaceTest {
    static Canvas c; static int bad; static Box e; static double k = 1; static Window w; static Here t; static Steady calm = new Steady(); static Rect now = Rect.Empty; static bool label; static string trail = ""; static int fades; static bool busy;
    static T Add<T>(T b, double x, double width, double h) where T : FrameworkElement { b.Width = width; b.Height = h; Canvas.SetLeft(b, x); Canvas.SetTop(b, 84 - h / 2); c.Children.Add(b); return b; }
    static Button B(double x, double width) { return Add(new Button { Content = "x" }, x, width, 28); }
    static void Ui(Action a) { w.Dispatcher.Invoke(a); }
    static void Clear() { for (int i = c.Children.Count - 1; i >= 0; i--) if (c.Children[i] != e) c.Children.RemoveAt(i); }
    // As in the program: one thread looks, the other asks every 25 ms where the mic is. "trail" keeps every change.
    static void Tick() { bool tx, was = calm.Faded; var g = t.Last; var r = calm.Next(g, DateTime.UtcNow, t.Front, busy, false, out tx); if (r != now) { trail += r.IsEmpty ? " hidden" : " " + Math.Round(r.X); now = r; } label = tx; if (calm.Faded && !was) fades++; }
    static void Run(int ms) { var end = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < end) { Tick(); Thread.Sleep(25); } }
    // Where is it, in the row's own units, and does it touch anything?
    static string Look() {
      bool text = label; var s = now; if (s.IsEmpty) return "hidden"; string hit = ""; double at = 0;
      Ui(delegate { var o = c.PointToScreen(new Point(0, 0)); at = Math.Round((s.Left - o.X) / k); foreach (FrameworkElement f in c.Children) { var p = f.PointToScreen(new Point(0, 0)); var q = new Rect(p.X, p.Y, f.Width * k, f.Height * k); q.Intersect(s); if (!q.IsEmpty && q.Width > 0.5 && q.Height > 0.5) hit = " HITS SOMETHING"; } });
      return at + (text ? " with text" : " mic only") + hit;
    }
    static void Is(string n, string want) { var got = Look(); Console.WriteLine((got == want ? "ok   " : "BAD  ") + n + (got == want ? "" : ": " + got + ", want " + want)); if (got != want) bad++; }
    [STAThread] static int Main() {
      w = new Window { Left = -6000, Top = -6000, Width = 800, Height = 200, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None }; c = new Canvas(); w.Content = c;
      e = new Box { Width = 700, Height = 50 }; Canvas.SetLeft(e, 10); Canvas.SetTop(e, 10); c.Children.Add(e); B(10, 28); B(600, 50); B(660, 28); w.Show();
      t = new Here(new WindowInteropHelper(w).Handle); k = PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11;
      var th = new Thread(delegate() { try { Cases(); } catch (Exception x) { Console.WriteLine(x); bad++; } Console.WriteLine(bad + " bad"); Environment.Exit(bad); }); th.SetApartmentState(ApartmentState.MTA); th.Start(); System.Windows.Threading.Dispatcher.Run(); return 1;
    }
    // The timeline of a real recording: what each look found after switching chats, in milliseconds.
    static void Replay() {
      var good = new Rect(3496, 1288, 72, 28); var row = new[] { new Rect(3431, 1286, 32, 32), new Rect(3465, 1288, 28, 28), new Rect(3982, 1288, 130, 28) }; var half = new[] { row[0], row[2] };
      var steps = new[] { Tuple.Create(0, 1), Tuple.Create(330, 0), Tuple.Create(470, 2), Tuple.Create(670, 1), Tuple.Create(730, 0), Tuple.Create(900, 1) };
      var q = new Steady(); var t0 = new DateTime(2026, 12, 26); bool tx; int moves = 0, fade = 0; bool was = false; Rect p = Rect.Empty; Seen g = null; int k = 0;
      for (int ms = -1000; ms < 2500; ms += 25) {
        var d = t0.AddMilliseconds(ms); if (ms == -1000) g = new Seen { What = Found.Row, Mic = good, Text = true, Row = row, Times = 5, First = d.AddSeconds(-5) };
        while (k < steps.Length && steps[k].Item1 <= ms) { int m = steps[k++].Item2; g = m == 0 ? new Seen { What = Found.Nothing, First = d } : new Seen { What = Found.Row, Band = new Rect(3390, 1270, 860, 60), Mic = m == 1 ? good : new Rect(3466, 1286, 82, 32), Text = true, Row = m == 1 ? row : half, First = d }; }
        if (ms % 200 == 0 && ms > 900) g.Times++;
        var r = q.Next(g, d, true, false, false, out tx); if (ms > -1000 && r != p) moves++; p = r; if (q.Faded && !was) fade++; was = q.Faded;
      }
      bool ok = moves == 0 && fade == 1 && !q.Faded && p == good; Console.WriteLine((ok ? "ok   " : "BAD  ") + "your recording: moved or blinked " + moves + " times, faded " + fade + " time"); if (!ok) bad++;
    }
    // The neighbour is no longer drawn. A blink of Orca's buttons: ours stays. Really gone (you go to another bot): ours goes too and does not hang in the air.
    static void Leaves() {
      var here = new Rect(3496, 1288, 72, 28); var there = new Rect(3826, 1288, 72, 28); var row = new[] { new Rect(3431, 1286, 32, 32), new Rect(3465, 1288, 28, 28), new Rect(4100, 1288, 130, 28) };
      // name, how long it is gone, does Orca say so (or does it name another place at once), where it is after, hidden after at most, right place after at most
      var cases = new[] { Tuple.Create("a blink of 200 ms", 200, true, here, -1, 0), Tuple.Create("gone for 600 ms, same place after", 600, true, here, 300, 600), Tuple.Create("gone for 600 ms, other place after", 600, true, there, 300, 950), Tuple.Create("another place at once", 600, false, there, -1, 450) };
      foreach (var c in cases) {
        var q = new Steady(); var t0 = new DateTime(2026, 12, 31); bool tx; int hid = -1, right = -1; Seen g = null;
        for (int ms = -1000; ms < 2500; ms += 25) {
          var d = t0.AddMilliseconds(ms); if (ms == -1000) g = new Seen { What = Found.Row, Mic = here, Text = true, Row = row, Times = 5, First = d.AddSeconds(-5) };
          if (ms == 50 && c.Item3) g = new Seen { What = Found.Unsure, First = d }; if (ms == (c.Item3 ? c.Item2 : 50)) g = new Seen { What = Found.Row, Mic = c.Item4, Text = true, Row = row, Band = new Rect(3390, 1270, 860, 60), First = d }; if (ms % 200 == 0 && ms > 50) g.Times++;
          var r = q.Next(g, d, true, false, ms >= 0 && ms < (c.Item3 ? c.Item2 : 75), out tx); if (ms >= 0 && r.IsEmpty && hid < 0) hid = ms; if (r != c.Item4) right = -1; else if (right < 0) right = Math.Max(0, ms);
        }
        bool ok = (c.Item5 < 0 ? hid < 0 : hid >= 0 && hid <= c.Item5) && right >= 0 && right <= c.Item6; Console.WriteLine((ok ? "ok   " : "BAD  ") + "neighbour: " + c.Item1 + ": " + (hid < 0 ? "never hidden" : "hidden after " + hid + " ms") + ", right place after " + right + " ms"); if (!ok) bad++;
      }
    }
    // Seeing whether a button is still drawn: made-up pictures, nothing is read from the screen.
    class Fake : Drawn { public int[] P; protected override int[] Take(Rect r) { return P; } }
    static int[] Pic(int paper, int ink, int from) { var p = new int[784]; for (int i = 0; i < p.Length; i++) p[i] = i >= from && i < from + 90 ? ink : paper; return p; }
    static void Sees() {
      var f = new Fake(); var r = new Rect(0, 0, 28, 28); Action<string, bool> say = delegate(string n, bool ok) { Console.WriteLine((ok ? "ok   " : "BAD  ") + n); if (!ok) bad++; };
      f.P = Pic(0x1E1E1E, 0x1E1E1E, 0); say("an empty spot is not remembered as a button", !f.Keep(r) && !f.Gone());
      f.P = Pic(0x1E1E1E, 0xC8C8C8, 300); say("a button is remembered and still there", f.Keep(r) && !f.Gone());
      f.P = Pic(0x2D2D2D, 0xD2D2D2, 300); say("the mouse over it changes its colour a little: still there", !f.Gone());
      f.P = Pic(0x1E1E1E, 0x1E1E1E, 0); say("nothing drawn there: gone", f.Gone()); f.P = Pic(0xFFFFFF, 0x202020, 500); say("something else drawn there: gone", f.Gone()); f.P = null; say("no picture: not gone", !f.Gone());
    }
    static void Cases() {
      Replay(); Leaves(); Sees(); var look = new Thread(delegate() { while (true) { t.Refresh(); Thread.Sleep(100); } }); look.IsBackground = true; look.SetApartmentState(ApartmentState.MTA); look.Start();
      Ui(delegate { B(44, 28); }); Run(1600); Is("normal chat", "75 with text");
      foreach (int late in new[] { 60, 130, 400 }) {   // Orca throws the box away and builds a new one, the permission button a moment later
        trail = ""; fades = 0; Ui(delegate { c.Children.Clear(); }); Run(30); Ui(delegate { e = new Box { Width = 700, Height = 50 }; Canvas.SetLeft(e, 10); Canvas.SetTop(e, 10); c.Children.Add(e); B(10, 28); B(600, 50); B(660, 28); }); Run(late); Ui(delegate { B(44, 28); }); Run(1800);
        bool ok = trail == ""; Console.WriteLine((ok ? "ok   " : "BAD  ") + "chat switch, permission button after " + late + " ms: " + (ok ? "stays still, fades " + fades + " times" : "moved:" + trail)); if (!ok) bad++; Is("  and is in the right place", "75 with text");
      }
      Button more = null; Ui(delegate { more = B(76, 130); }); Run(1300); Is("a new button where the mic was: moves away", "209 with text");
      Ui(delegate { Add(new ComboBox(), 214, 90, 28); Add(new CheckBox { Content = "Plan" }, 308, 60, 20); }); Run(1700); Is("a list and a checkbox join", "371 with text");
      Ui(delegate { Clear(); B(10, 28); B(44, 28); B(130, 80); B(660, 28); }); Run(3300); Is("room for the mic only", "75 mic only");
      Ui(delegate { Clear(); B(10, 28); B(44, 28); B(84, 80); B(170, 28); B(660, 28); }); Run(3300); Is("no room there: takes the next free spot", "201 with text");
      Ui(delegate { Clear(); for (int i = 0; i < 25; i++) B(10 + i * 28, 26); }); Run(3300); Is("the row is full", "hidden"); busy = true; Run(300); bool up = !now.IsEmpty && now.Bottom <= t.Box.Current.BoundingRectangle.Top; Console.WriteLine((up ? "ok   " : "BAD  ") + "full, but listening: shows above the box"); if (!up) bad++; busy = false;
      Ui(delegate { c.Children.Clear(); }); Run(1500); Is("no chat open", "hidden");
      var rnd = new Random(7); int free = 0, hits = 0; Ui(delegate { e = new Box { Width = 500, Height = 90 }; Canvas.SetLeft(e, 60); Canvas.SetTop(e, -30); c.Children.Add(e); }); for (int n = 0; n < 6; n++) {
        bool room = false; Ui(delegate { Clear(); double at = 60, end = 0; int m = 3 + rnd.Next(9); for (int i = 0; i < m; i++) { double wd = 24 + rnd.Next(90), gap = rnd.Next(4) == 0 ? rnd.Next(110) : 2 + rnd.Next(8); if (i > 0) at = end + gap; if (at + wd > 560) break; if (i > 0 && at - end >= 28 * 1.3 + 0.5) room = true; B(at, wd); end = at + wd; } if (560 - end >= 28 * 1.3 + 0.5) room = true; });
        Run(1700); var got = Look(); if (got.Contains("HITS")) hits++; if (room) free++; if (room && got == "hidden") { Console.WriteLine("BAD  random row " + n + " had room, but it is hidden"); bad++; }
      }
      Console.WriteLine((hits == 0 ? "ok   " : "BAD  ") + "6 random rows, " + free + " with room: touched something " + hits + " times"); bad += hits;
    }
  }
}
