using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace CCVoiceButton {
  // Looks at Orca's window through Windows' newer accessibility interface. The older one (System.Windows.Automation) keeps
  // a little memory for good with every look, and the mic looks all day: that came to hundreds of MB. Typing still uses the older one.
  [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IWhat { }
  [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFacts { void AddProperty(int id); }
  [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMany { int Length(); IOne Get(int i); }
  [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IOne { void _1(); void _2(); void _3(); void _4(); void _5(); IMany FindAll(int scope, IWhat what, IFacts facts); IOne Again(IFacts facts); void _8(); void _9(); [return: MarshalAs(UnmanagedType.Struct)] object Fact(int id); }
  [ComImport, Guid("4042c624-389c-4afc-a630-9df854a541fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IWalk { void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); IOne Parent(IOne e, IFacts facts); }
  [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IEye {
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); IOne OfWindow(IntPtr h, IFacts facts); IOne AtPoint(N.POINT p, IFacts facts); void _10(); void _11(); IWalk Walk();
    void _13(); void _14(); void _15(); void _16(); void _17(); IFacts NewFacts(); void _19(); void _20(); IWhat Has(int id, [MarshalAs(UnmanagedType.Struct)] object value); void _22(); void _23(); void _24(); void _25(); IWhat Either(IWhat a, IWhat b);
  }

  // One thing in the window, with what was true of it at the moment of the look. Free it when done; the rest is for the garbage collector.
  sealed class Thing {
    IOne one; public readonly Rect At = Rect.Empty; public readonly int Kind; public readonly bool Hidden, HasKeys; public readonly string Class; public readonly int[] Id;
    public const int Button = 50000, CheckBox = 50002, ComboBox = 50003, Edit = 50004, Link = 50005, Image = 50006, MenuItem = 50011, Text = 50020, SplitButton = 50031;
    static readonly IEye eye = (IEye)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9")));
    static readonly IWalk walk = eye.Walk(); static readonly IFacts facts = Facts();
    static IFacts Facts() { var f = eye.NewFacts(); foreach (var id in new[] { 30000, 30001, 30003, 30008, 30012, 30022 }) f.AddProperty(id); return f; }
    public static IWhat Of(params int[] kinds) { IWhat w = null; foreach (var k in kinds) { var one = eye.Has(30003, k); w = w == null ? one : eye.Either(w, one); } return w; }

    // Something that Orca takes away during the look counts as hidden; the rest of the look still holds.
    Thing(IOne o) {
      one = o; Class = ""; try {
        Id = o.Fact(30000) as int[]; Kind = Convert.ToInt32(o.Fact(30003)); HasKeys = true.Equals(o.Fact(30008)); Class = o.Fact(30012) as string ?? ""; Hidden = true.Equals(o.Fact(30022));
        var r = o.Fact(30001) as double[]; if (r != null && r.Length == 4 && r[2] >= 0 && r[3] >= 0) At = new Rect(r[0], r[1], r[2], r[3]);
      } catch (COMException) { Hidden = true; }
    }
    static Thing New(IOne o) { return o == null ? null : new Thing(o); }
    public static Thing Window(IntPtr h) { return New(eye.OfWindow(h, facts)); }
    public static Thing Point(double x, double y) { return New(eye.AtPoint(new N.POINT { X = (int)x, Y = (int)y }, facts)); }
    public Thing Parent() { return New(walk.Parent(one, facts)); }
    public Thing Again() { return New(one.Again(facts)); }
    public List<Thing> All(IWhat what) { var l = new List<Thing>(); var m = one.FindAll(4, what, facts); if (m == null) return l; try { int n = m.Length(); for (int i = 0; i < n; i++) l.Add(New(m.Get(i))); } finally { Marshal.ReleaseComObject(m); } return l; }
    public bool Is(int[] id) { if (Id == null || id == null || Id.Length != id.Length) return false; for (int i = 0; i < id.Length; i++) if (Id[i] != id[i]) return false; return true; }
    public bool Is(Thing t) { return t != null && Is(t.Id); }
    public void Free() { var o = one; one = null; if (o != null) Marshal.ReleaseComObject(o); }
    public static void Free(IEnumerable<Thing> l, Thing keep) { foreach (var t in l) if (t != keep) t.Free(); }
  }
}
