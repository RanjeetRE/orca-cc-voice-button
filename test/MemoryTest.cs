// Checks that looking at the window all day keeps no memory: many looks, then Windows' own count of memory still in use.
// Uses a window far outside the screen that never takes the focus, so nothing is visible.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
namespace CCVoiceButton {
  class Box : TextBox { protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); } class Peer : TextBoxAutomationPeer { public Peer(TextBox t) : base(t) { } protected override string GetClassNameCore() { return "tiptap ProseMirror"; } } }
  class Here : Target { readonly IntPtr h; public Here(IntPtr h) : base("") { this.h = h; } protected override IntPtr Foreground() { return h; } }
  static class MemoryTest {
    [StructLayout(LayoutKind.Sequential)] struct Sum { public uint cb; public IntPtr Used, Committed, Reserved, Max; }
    [DllImport("kernel32")] static extern uint GetProcessHeaps(uint n, IntPtr[] h); [DllImport("kernel32")] static extern bool HeapSummary(IntPtr h, uint f, ref Sum s);
    static long Used() {
      for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } Thread.Sleep(50); var l = new IntPtr[256]; uint n = GetProcessHeaps(256, l); long t = 0;
      for (int i = 0; i < n && i < 256; i++) { var s = new Sum(); s.cb = (uint)Marshal.SizeOf(typeof(Sum)); if (HeapSummary(l[i], 0, ref s)) t += s.Used.ToInt64(); } return t;
    }
    static int bad;
    static int Loop(int seconds, Action look) { int n = 0; for (var end = DateTime.UtcNow.AddSeconds(seconds); DateTime.UtcNow < end; n++) look(); return n; }
    static void Is(string what, double most, Action look) {
      Loop(5, look); long a = Used(); int times = Loop(9, look); double each = (Used() - a) / 1024.0 / times; bool ok = each < most;
      Console.WriteLine((ok ? "ok   " : "BAD  ") + what + ": " + times + " times, keeps " + each.ToString("0.00") + " KB each"); if (!ok) bad++;
    }
    [STAThread] static int Main() {
      var w = new Window { Left = -6000, Top = -6000, Width = 800, Height = 300, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None }; var c = new Canvas(); w.Content = c;
      Action<FrameworkElement, double, double, double, double> put = delegate(FrameworkElement f, double x, double y, double wd, double h) { f.Width = wd; f.Height = h; Canvas.SetLeft(f, x); Canvas.SetTop(f, y); c.Children.Add(f); };
      put(new Box(), 10, 10, 700, 50); foreach (var x in new[] { 10, 44, 600, 660 }) put(new Button { Content = "x" }, x, 70, 28, 28); for (int i = 0; i < 30; i++) put(new Button { Content = "x" }, 10 + i % 30 * 24, 120 + i / 30 * 30, 20, 20); w.Show();
      var t = new Here(new WindowInteropHelper(w).Handle); var th = new Thread(delegate() {
        try {
          for (int i = 0; i < 20 && (t.Last == null || t.Box == null); i++) { t.Refresh(); Thread.Sleep(120); } if (t.Box == null) throw new Exception("no message box found");
          var f = BindingFlags.Instance | BindingFlags.NonPublic; var settle = typeof(Target).GetMethod("Settle", f); var find = typeof(Target).GetMethod("Find", f); var cover = typeof(Target).GetMethod("Cover", f); var h = new object[] { t.Window }; var r = new object[] { t.Perm };
          Is("a look at the row", 5, delegate { settle.Invoke(t, null); }); Is("a search for the box", 5, delegate { find.Invoke(t, h); }); Is("what is on top of the mic", 0.3, delegate { cover.Invoke(t, r); });
        } catch (Exception x) { Console.WriteLine(x); bad++; } Console.WriteLine(bad + " bad"); Environment.Exit(bad);
      }); th.SetApartmentState(ApartmentState.MTA); th.Start(); System.Windows.Threading.Dispatcher.Run(); return 1;
    }
  }
}
