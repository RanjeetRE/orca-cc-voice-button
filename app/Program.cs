using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CCVoiceButton {
  enum Mode { Idle, Starting, Listening, Writing, Error, Asking }

  class MicWindow : Window {
    readonly string root; readonly Target target; readonly IListener ear; readonly bool spaceKey;
    Mode mode = Mode.Idle; string tip = ""; volatile bool stop, cancel, sendAfter, letGo, ready, elsewhere; bool enterKey, warned; readonly AutoResetEvent go = new AutoResetEvent(false); IntPtr hwnd;
    readonly Border back = new Border(); readonly System.Windows.Shapes.Path mic = new System.Windows.Shapes.Path(); readonly Ellipse ring = new Ellipse(); readonly ToolTip hint = new ToolTip(); readonly TextBlock label = new TextBlock(); readonly Grid face = new Grid(); const double Tall = Target.Tall, Wide = Target.Wide;
    DateTime down, spaceAt = DateTime.MinValue; bool startedByPress, spaceDown, spaceUsed, hotkey; int holdMs = 450; Rect placed = Rect.Empty; readonly Steady steady = new Steady(); DateTime told = DateTime.MinValue; DateTime lastUse = DateTime.UtcNow;
    static readonly Color On = Color.FromRgb(0xDD, 0x6B, 0x20);

    public MicWindow(string root, Target target, IListener ear, bool spaceKey) {
      this.root = root; this.target = target; this.ear = ear; this.spaceKey = spaceKey; front = delegate { if (hwnd != IntPtr.Zero) Place(); };
      WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Width = 28; Height = 28; Left = -5000; Top = -5000; Title = "CC Voice Button";
      mic.Data = Geometry.Parse("M12,2 A3,3 0 0 0 9,5 L9,12 A3,3 0 0 0 15,12 L15,5 A3,3 0 0 0 12,2 Z M19,10 L19,12 A7,7 0 0 1 5,12 L5,10 M12,19 L12,22"); mic.StrokeThickness = 2; mic.StrokeStartLineCap = mic.StrokeEndLineCap = PenLineCap.Round; mic.StrokeLineJoin = PenLineJoin.Round;
      ring.StrokeThickness = 1.5; ring.Width = ring.Height = 26; ring.Visibility = Visibility.Hidden;
      var icon = new Canvas(); icon.Width = icon.Height = 24; icon.Children.Add(mic); var box = new Viewbox(); box.Child = icon; box.Width = box.Height = 15;
      box.HorizontalAlignment = HorizontalAlignment.Left; box.Margin = new Thickness(6.5, 0, 0, 0); ring.HorizontalAlignment = HorizontalAlignment.Left;
      label.Text = "/voice"; label.FontFamily = new FontFamily("Segoe UI"); label.FontSize = 12.5; label.VerticalAlignment = VerticalAlignment.Center; label.HorizontalAlignment = HorizontalAlignment.Left; label.Margin = new Thickness(27, 0, 0, 1);
      var g = face; g.Width = Wide; g.Height = Tall; back.CornerRadius = new CornerRadius(7); back.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); g.Children.Add(back); g.Children.Add(ring); g.Children.Add(box); g.Children.Add(label); var v = new Viewbox(); v.Child = g; Content = v;
      hint.Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)); hint.Foreground = new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE4)); hint.BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x45, 0x45)); hint.FontSize = 11; hint.Padding = new Thickness(8, 4, 8, 4); hint.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; hint.VerticalOffset = -4;
      ToolTip = hint; MouseEnter += delegate { Paint(); }; MouseLeave += delegate { Paint(); };
      MouseLeftButtonDown += delegate { down = DateTime.UtcNow; CaptureMouse(); if (mode == Mode.Idle || mode == Mode.Error) { startedByPress = true; Begin(); } else startedByPress = false; };
      MouseLeftButtonUp += delegate { ReleaseMouseCapture(); if (!startedByPress) Finish(); else if ((DateTime.UtcNow - down).TotalMilliseconds > 700) LetGo(); };   // click = on/off, hold = while held, then send
      MouseRightButtonUp += delegate { Cancel(); };
      SourceInitialized += delegate {
        hwnd = new WindowInteropHelper(this).Handle; N.SetWindowLong(hwnd, -20, N.GetWindowLong(hwnd, -20) | 0x08000000 | 0x80);   // never takes the focus, not in Alt+Tab
        HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m == 0x21) { done = true; return new IntPtr(3); } if (m == 0x312) { done = true; if (w.ToInt32() == 2 && (mode == Mode.Listening || mode == Mode.Writing)) { sendAfter = true; Finish(); } } return IntPtr.Zero; });
      };
      Loaded += delegate {
        int d = 1; N.SystemParametersInfo(22, 0, ref d, 0); holdMs = Math.Min(450, (d + 1) * 250 - 40);
        Run(Work); Run(delegate { while (true) { target.Refresh(); if (!target.Front) Thread.Sleep(250); else for (int i = 0; i < 3; i++) { Thread.Sleep(25); if (target.Watch()) break; } } });
        var t = new DispatcherTimer(DispatcherPriority.Input); t.Interval = TimeSpan.FromMilliseconds(25); t.Tick += delegate { Place(); if (spaceKey) Space(); EnterKey((mode == Mode.Listening || mode == Mode.Writing) && target.Front && !elsewhere); }; t.Start(); Set(Mode.Idle, null);
        N.SetWinEventHook(3, 3, IntPtr.Zero, front, 0, 0, 0);   // another window comes to the front: do not wait for the next look
      };
    }
    static void Run(ThreadStart f) { var t = new Thread(f); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
    void Log(string s) { try { var f = System.IO.Path.Combine(root, "cc-voice-button.log"); if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + s + "\r\n"); } catch { } }

    // The mic lies directly on Orca's window, not on top of everything: what covers Orca covers the mic too, with no delay.
    void OnOrca() {
      var o = target.Window; if (o == IntPtr.Zero) return; var over = N.GetWindow(o, 3); for (int i = 0; i < 400 && over != IntPtr.Zero; i++) { if (over == hwnd) return; over = N.GetWindow(over, 3); }
      over = N.GetWindow(o, 3); bool top = over == IntPtr.Zero || (N.GetWindowLong(over, -20) & 8) != 0; N.SetWindowPos(hwnd, top ? IntPtr.Zero : over, 0, 0, 0, 0, 0x13);
    }
    readonly N.Happened front;
    void Place() {
      bool text; var g = target.Last; var r = steady.Next(g, DateTime.UtcNow, target.Here || (target.Busy && target.Shown), mode != Mode.Idle && mode != Mode.Error, target.Gone, out text);
      if (r.IsEmpty) { if (Visibility == Visibility.Visible) { Visibility = Visibility.Hidden; if (target.Here) Log("mic hidden: " + (g == null ? "" : g.What.ToString()) + (target.Gone ? ", with its neighbour" : "")); } placed = Rect.Empty; return; }
      N.RECT w; if (g.Window.Width > 0 && N.GetWindowRect(target.Window, out w) && w.R - w.L == (int)g.Window.Width && w.B - w.T == (int)g.Window.Height) r.Offset(w.L - g.Window.X, w.T - g.Window.Y);   // you drag Orca's window: go with it
      if (r != placed) { if (!placed.IsEmpty && Math.Abs(placed.X - r.X) > 2 && (DateTime.UtcNow - told).TotalMilliseconds > 500) { told = DateTime.UtcNow; Log("mic moved by " + (int)(r.X - placed.X) + " px" + (g.Follow ? " with its neighbour" : "")); } placed = r; label.Visibility = text ? Visibility.Visible : Visibility.Collapsed; face.Width = text ? Wide : Tall; N.SetWindowPos(hwnd, IntPtr.Zero, (int)r.Left, (int)r.Top, (int)r.Width, (int)r.Height, 0x14); }
      OnOrca(); if (Visibility != Visibility.Visible) { Visibility = Visibility.Visible; OnOrca(); }
      Fade(mode == Mode.Idle && (steady.Faded || !ready) ? 0.45 : 1);
    }
    double shade = 1; void Fade(double to) { if (to == shade) return; shade = to; face.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(160))); }
    // Enter while listening: first write down the last words, then send.
    void EnterKey(bool on) { if (on == enterKey) return; if (on) { enterKey = N.RegisterHotKey(hwnd, 2, 0, 13); if (!enterKey && !warned) { warned = true; Log("Enter cannot be caught: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error()); } } else { N.UnregisterHotKey(hwnd, 2); enterKey = false; } }
    // Hold Space in the message box, as in Claude's terminal.
    void Space() {
      bool isDown = (N.GetAsyncKeyState(0x20) & 0x8000) != 0 && target.Front;
      if (isDown && !spaceDown) { spaceDown = true; spaceAt = DateTime.UtcNow; spaceUsed = false; foreach (var m in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) if ((N.GetAsyncKeyState(m) & 0x8000) != 0) spaceUsed = true; }
      else if (isDown && !spaceUsed && (DateTime.UtcNow - spaceAt).TotalMilliseconds >= holdMs) {
        spaceUsed = true; if ((mode == Mode.Idle || mode == Mode.Error) && target.Focused()) { hotkey = N.RegisterHotKey(hwnd, 1, 0, 0x20); Keys.Edit(1, ""); Begin(); } else if (mode == Mode.Idle) Log("Space held, but " + target.Why);   // swallow the repeats, take back the one space
      } else if (!isDown && spaceDown) { spaceDown = false; if (hotkey) { N.UnregisterHotKey(hwnd, 1); hotkey = false; LetGo(); } }
    }
    public void Toggle() { if (mode == Mode.Idle || mode == Mode.Error) Begin(); else Finish(); }
    void Begin() { stop = cancel = sendAfter = letGo = elsewhere = false; Set(Mode.Starting, null); go.Set(); }
    void Finish() { stop = true; }
    void LetGo() { letGo = sendAfter = true; Finish(); }   // held, and let go: your words go off by themselves
    public void Cancel() { cancel = true; stop = true; }

    void Set(Mode m, string msg) {
      if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(new Action(delegate { Set(m, msg); })); return; }
      mode = m; tip = msg ?? (m == Mode.Idle ? "Click to dictate. Or hold it, or Space, and let go to send" : m == Mode.Starting ? "Starting…" : m == Mode.Listening ? "Listening. Click to stop, Enter to send, right-click to cancel" : "Finishing…"); hint.Content = tip; Paint();
      if (m == Mode.Error) { var t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(8); t.Tick += delegate { t.Stop(); if (mode == Mode.Error) Set(Mode.Idle, null); }; t.Start(); }
    }
    // Claude's own window, when it has a question, opens over Orca just above the message box.
    public System.Drawing.Point AboveBox() { for (int i = 0; i < 50 && target.Perm.IsEmpty; i++) Thread.Sleep(100); var r = target.Perm; return r.IsEmpty ? new System.Drawing.Point(200, 200) : new System.Drawing.Point((int)r.Left, Math.Max(40, (int)(r.Top - r.Height * 22))); }
    public void Question(string q) { if (q == null) Set(Mode.Idle, null); else Set(Mode.Asking, q); }
    void Paint() {
      var c = mode == Mode.Listening ? Colors.White : mode == Mode.Error ? Color.FromRgb(0xE5, 0x48, 0x4D) : mode == Mode.Idle ? (IsMouseOver ? Color.FromRgb(0xE8, 0xE8, 0xE8) : Color.FromRgb(0xA0, 0xA0, 0xA0)) : On;
      mic.Stroke = label.Foreground = new SolidColorBrush(c); mic.Fill = mode == Mode.Listening ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)) : null;
      back.Background = new SolidColorBrush(mode == Mode.Listening ? On : IsMouseOver ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(1, 0, 0, 0));
      if (mode == Mode.Starting || mode == Mode.Writing || mode == Mode.Asking) { mic.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }); } else mic.BeginAnimation(OpacityProperty, null);
    }

    // For checking the look: the three states next to each other in a picture, nothing on screen.
    public void Picture(string file) {
      var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(780, 90, 288, 288, PixelFormats.Pbgra32); int x = 4; Content = null;
      foreach (var m in new[] { Mode.Idle, Mode.Listening, Mode.Error }) {
        mode = m; Paint(); face.Measure(new Size(Wide, Tall)); face.Arrange(new Rect(0, 0, Wide, Tall)); face.UpdateLayout(); var d = new DrawingVisual(); using (var c = d.RenderOpen()) { c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)), null, new Rect(x - 4, 0, 86, 30)); c.DrawRectangle(new VisualBrush(face), null, new Rect(x, 1, Wide, Tall)); } bmp.Render(d); x += 86;
      }
      var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp)); using (var f = File.Create(file)) e.Save(f);
    }
    void Work() {
      try { ready = ear.Ensure(); Log("listener ready: " + ready); } catch (Exception e) { Log("listener: " + e.Message); }
      while (true) {
        if (!go.WaitOne(700)) { ear.Tidy(); if (ear.Uses > 40 || (ear.Uses > 0 && (DateTime.UtcNow - lastUse).TotalHours > 6)) try { ready = false; ear.Close(); ready = ear.Ensure(); lastUse = DateTime.UtcNow; } catch (Exception e) { Log("restart: " + e.Message); } continue; }
        try { Speak(); } catch (Exception e) { Log("error: " + e); Set(Mode.Error, e.Message); } lastUse = DateTime.UtcNow;
      }
    }
    void Speak() {
      var sw = System.Diagnostics.Stopwatch.StartNew(); if (!target.Focus()) { Log("no message box: " + target.Why); Set(Mode.Error, "Click in the message box first"); return; }
      string err; bool ok = ear.Start(out err); ready = ok || ready; if (!ok) { Log("not started: " + err); Set(Mode.Error, err); return; }
      long t0 = sw.ElapsedMilliseconds; Set(Mode.Listening, null); var w = new Typist(target); target.Adopt(); target.Busy = true; try { bool self = false; long first = 0; string heard = "";
      while (!stop) {
        var s = ear.Text(); if (s.Length > 0) { if (first == 0) first = sw.ElapsedMilliseconds; if (!Typist.Fewer(heard, s)) heard = s; w.Live(w.Rest(s)); w.Watch(); } if (w.Gone) { if (target.Same()) break; Log("another chat: going on there"); w.Next(); }   // sent = done; another chat = go on in its box
        if (!ear.Recording()) { self = true; break; } elsewhere = !target.Focused(); Thread.Sleep(60);   // Enter is only ours while the keyboard is in the message box
      }
      if (cancel) { ear.Cancel(); w.Undo(); Log("cancelled"); Set(Mode.Idle, null); return; }
      Set(Mode.Writing, null); long t1 = sw.ElapsedMilliseconds; string last = ear.Stop(); if (last.Length + 15 < heard.Length && Typist.Fewer(heard, last)) { Log("Claude's final text was " + (heard.Length - last.Length) + " letters shorter than what it had shown: kept the longer one"); last = heard; } if (sendAfter) last = Typist.AsSaid(heard, last); long t2 = sw.ElapsedMilliseconds; int live = w.Own.Length;
      // The box is not in front: your words wait here until it is, however long that takes. Click in the box or on the mic to get them, right-click to throw them away.
      bool sentBefore = false; int waits = 0, left = 0; stop = false;
      while (last.Length > 0 && !cancel) {
        if (w.Gone) { sentBefore = true; w.Next(); } var rest = w.Rest(last); left = sentBefore ? rest.Length : 0; if (rest.Length == 0 || (w.Finish(rest) && !w.Gone)) break;
        if (++waits == 10) Set(Mode.Writing, "Your words are waiting: click in the message box"); elsewhere = !target.Focused(); if (stop) { stop = false; target.Focus(); } Thread.Sleep(100);
      }
      Log("started in " + t0 + " ms, first words after " + first + " ms, " + last.Length + " letters after " + (t1 - t0) / 1000 + " s, finished in " + (t2 - t1) + " + " + (sw.ElapsedMilliseconds - t2) + " ms (live " + live + " letters, kept through " + w.Holds + " pauses up to " + w.Longest + " ms, corrected up to " + w.Back + " letters back, " + w.Puts + " times without the keyboard)" + (self ? ", stopped by itself" : "") + (w.Frozen ? ", you typed in between" : "") + (sentBefore ? ", you sent the message meanwhile, " + left + " letters put into the box again" : "") + (w.Bad ? ", the box does NOT show it all" : "") + (cancel ? ", thrown away" : ""));
      if (sendAfter && !sentBefore && !w.Bad && !cancel && (last.Length == 0 ? !letGo : w.Own.Length > 0) && target.Focused()) {
        Dispatcher.Invoke(new Action(delegate { mode = Mode.Idle; EnterKey(false); })); Thread.Sleep(80); Keys.Enter(); Log(letGo ? "let go: sent" : "sent with Enter"); Set(Mode.Idle, null); return;
      }
      if (letGo && last.Length > 0) Log("let go: not sent" + (cancel ? ", cancelled" : sentBefore ? ", you sent it yourself" : w.Bad ? ", the box does not show it all" : ", the keyboard is elsewhere"));
      if (last.Length == 0) Set(Mode.Error, "Heard no words"); else if (w.Bad) Set(Mode.Error, "Please check the text in the box"); else Set(Mode.Idle, null);
      } finally { target.Busy = false; }
    }
  }

  static class Program {
    static string Arg(string[] a, string n, string d) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
    // Claude Code runs us like this for every sentence in the hidden listener: keep the text for the button, block the rest.
    static void Hook(string data) {
      try { var o = (System.Collections.Generic.Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)).ReadToEnd()); var f = System.IO.Path.Combine(data, "heard.txt"); File.WriteAllText(f + ".tmp", Convert.ToString(o["prompt"]).Trim(), new UTF8Encoding(false)); File.Delete(f); File.Move(f + ".tmp", f); } catch { }
      var b = Encoding.UTF8.GetBytes("{\"decision\":\"block\",\"reason\":\"CC Voice Button typed this into Orca.\"}"); using (var s = Console.OpenStandardOutput()) s.Write(b, 0, b.Length);
    }
    [STAThread] static void Main(string[] a) {
      if (a.Length > 1 && a[0] == "--hook") { Hook(a[1]); return; }
      var root = Arg(a, "--data", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "cc-voice-button")); var app = Arg(a, "--app", "Orca"); var fake = Arg(a, "--fake", null); Directory.CreateDirectory(root);
      if (Arg(a, "--picture", null) != null) { new MicWindow(root, new Target(app), new FakeListener("x"), false).Picture(Arg(a, "--picture", null)); return; }
      bool mine; var one = new Mutex(true, "Local\\CCVoiceButton-" + app, out mine); if (!mine) return;
      IListener ear = fake != null ? (IListener)new FakeListener(fake) : new ClaudeListener(root, Arg(a, "--claude", "claude.exe")); var ui = new Application(); ui.ShutdownMode = ShutdownMode.OnExplicitShutdown;
      var win = new MicWindow(root, new Target(app), ear, Array.IndexOf(a, "--no-space") < 0); ui.Exit += delegate { ear.Close(); }; if (ear is ClaudeListener) { ((ClaudeListener)ear).Ask = win.Question; ((ClaudeListener)ear).Where = win.AboveBox; }
      // The plugin talks to us over stdin; when Orca closes, that ends and so do we.
      if (Array.IndexOf(a, "--stdin") >= 0) { var t = new Thread(delegate() { string l; while ((l = Console.In.ReadLine()) != null) { if (l == "toggle") win.Dispatcher.BeginInvoke(new Action(win.Toggle)); else if (l == "cancel") win.Dispatcher.BeginInvoke(new Action(win.Cancel)); else if (l == "quit") break; } ear.Close(); System.Diagnostics.Process.GetCurrentProcess().Kill(); }); t.IsBackground = true; t.Start(); }
      win.Show(); ui.Run(); GC.KeepAlive(one);
    }
  }
}
