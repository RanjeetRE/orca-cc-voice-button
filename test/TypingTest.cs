// Checks of the typing rules on a simulated box: build with "build-test.cmd", nothing appears on screen.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
namespace CCVoiceButton {
  class Sim : IBox {
    string text = ""; int caret; public bool Focus = true; public int Leave = -1; public string Other = ""; public int Low = int.MaxValue; public string Text { get { return text; } set { text = value; caret = value.Length; } }
    public bool Focused() { return Focus; } public virtual string Value() { return Text2(); }
    // Way = the text can be set from outside; Hidden = Orca is out of sight then, and what we read is old until a moment after you are back.
    public bool Way, Hidden, Moved; bool toEnd, slept; string old = ""; DateTime fresh = DateTime.MinValue;
    string Text2() { if (!Hidden) return text; if (!Focus) { if (!slept) { slept = true; old = text; } return old; } if (slept) { slept = false; fresh = DateTime.UtcNow.AddMilliseconds(60); } return DateTime.UtcNow < fresh ? old : text; }
    public bool CanPut() { return Way && !Moved; } public void Put(string all) { Value(); text = all; caret = 0; toEnd = true; Low = Math.Min(Low, text.Length); } public bool Awake() { return Focus; } public bool Same() { return !Moved; } public void Adopt() { Moved = false; } public virtual void Move(int by) { if (Leave < 0) { Do(0, "", by); return; } for (int i = 0; i < Math.Abs(by); i++) if (Focus) { Do(0, "", Math.Sign(by)); Key(); } } public void End() { toEnd = false; caret = text.Length; }
    // Leave = after so many keys you are in another window, and the rest of the keys go there.
    public virtual void Edit(int b, string a) { if (toEnd) End(); if (Leave < 0) { Do(b, a, 0); return; } for (int i = 0; i < b; i++) if (Focus) { Do(1, "", 0); Key(); } foreach (var c in a) if (Focus) { Do(0, c.ToString(), 0); Key(); } else Other += c; }
    void Key() { if (Leave > 0 && --Leave == 0) Focus = false; }
    protected void Do(int b, string a, int by) { if (caret - b < 0 || caret + by < 0 || caret + by > text.Length) throw new Exception("outside the text"); text = text.Substring(0, caret - b) + a + text.Substring(caret); caret += a.Length - b + by; Low = Math.Min(Low, text.Length); }
  }
  // A box that is as slow as a real one: every key takes a moment to arrive.
  class SlowSim : Sim {
    readonly double ms; DateTime free = DateTime.MinValue; readonly Queue<KeyValuePair<DateTime, Action>> q = new Queue<KeyValuePair<DateTime, Action>>(); public SlowSim(double ms) { this.ms = ms; }
    void Later(int n, Action a) { var now = DateTime.UtcNow; free = (free > now ? free : now).AddTicks((long)(n * ms * 10000)); q.Enqueue(new KeyValuePair<DateTime, Action>(free, a)); }
    public override void Move(int by) { for (int i = 0; i < Math.Abs(by); i++) Later(1, delegate { Do(0, "", Math.Sign(by)); }); }
    public override void Edit(int b, string a) { for (int i = 0; i < b; i++) Later(1, delegate { Do(1, "", 0); }); foreach (var c in a) { var s = c.ToString(); Later(1, delegate { Do(0, s, 0); }); } }
    public override string Value() { while (q.Count > 0 && q.Peek().Key <= DateTime.UtcNow) q.Dequeue().Value(); return Text; }
    public string Done() { while (q.Count > 0) { Value(); Thread.Sleep(5); } return Text; }
  }
  static class Test {
    static readonly string[] Few = "we should look at the first meeting notes and then send them to my team because it will be good for this project when people can read what has been done before lunch so that nothing gets lost on monday or later in may".Split(' ');
    static string Say(Random r, int words, bool marks) { var s = new StringBuilder(); bool cap = marks; for (int i = 0; i < words; i++) { var w = Few[r.Next(Few.Length)]; s.Append(i > 0 ? " " : "").Append(cap ? char.ToUpper(w[0]) + w.Substring(1) : w); cap = false; if (marks && r.Next(9) == 0) { s.Append(r.Next(2) == 0 ? "," : "."); cap = s[s.Length - 1] == '.'; } } return s.ToString(); }
    static string Letters(string s) { var o = new StringBuilder(); foreach (var c in s) if (char.IsLetterOrDigit(c)) o.Append(char.ToLowerInvariant(c)); return o.ToString(); }
    static string Plain(string s) { return s.Replace(",", "").Replace(".", "").ToLower(); }
    // 300 made-up talks: the current sentence grows, its last word changes, at a pause it disappears and comes back, sometimes with other commas and capitals.
    static void Talks() {
      int wrong = 0, erased = 0, behind = 0, most = 0; for (int seed = 0; seed < 300; seed++) {
        var r = new Random(seed); string done = ""; var b = new Sim { Text = seed % 3 == 0 ? "before " : "" }; string pre = b.Text; var t = new Typist(b); bool rough = seed % 2 == 0;
        for (int u = 0; u < 6; u++) {
          var final = Say(r, r.Next(4, seed % 10 == 0 ? 250 : 40), true); var words = (rough ? Plain(final) : final).Split(' '); var gap = done.Length > 0 ? " " : "";
          for (int n = 1; n <= words.Length; n += r.Next(1, 4)) { var now = string.Join(" ", words, 0, n); if (r.Next(5) == 0) now = now.Substring(0, now.Length - 1) + "x"; b.Low = int.MaxValue; int had = b.Text.Length; t.Live(done + gap + now); erased = Math.Max(erased, had - b.Low); if (Plain(b.Text).Length + 25 < Plain(pre + done + gap + now).Length) behind++; }
          t.Live(done + gap + string.Join(" ", words)); int full = b.Text.Length; b.Low = int.MaxValue; t.Live(done); t.Live(done + "."); if (b.Text.Length < full) wrong++; done += gap + final; t.Live(done);
        }
        int size = b.Text.Length; b.Low = int.MaxValue; t.Update(done); most = Math.Max(most, size - b.Low); if (b.Text != pre + done) { wrong++; if (wrong < 4) Console.WriteLine("     seed " + seed + " got  ..." + b.Text.Substring(Math.Max(0, b.Text.Length - 60)) + " want ..." + done.Substring(Math.Max(0, done.Length - 60))); }
      }
      Is("300 talks end exactly right", wrong.ToString(), "0"); Is("new words always appear", behind.ToString(), "0"); Is("never more than " + Typist.Near + " letters taken back while speaking (" + erased + ")", (erased <= Typist.Near).ToString(), "True"); Is("the end takes away little at once (" + most + " letters)", (most <= Typist.Near).ToString(), "True");
    }
    static int lost, aways, late, inAway;
    // You go to another window in the middle of a word, and come back later; at the end once more.
    static void Away(int part) {
      for (int seed = part * 10; seed < part * 10 + 10; seed++) {
        var r = new Random(seed); string done = ""; var b = new Sim { Text = seed % 3 == 0 ? "before " : seed % 3 == 1 ? "old text" : "", Leave = 0, Way = part % 3 > 0, Hidden = part % 3 == 2 }; string pre = seed % 3 == 1 ? "old text " : b.Text; var t = new Typist(b) { Tick = 2 }; int next = 0;
        for (int u = 0; u < 4; u++) {
          var final = Say(r, r.Next(10, 60), true); var words = (seed % 2 == 0 ? Plain(final) : final).Split(' '); var gap = done.Length > 0 ? " " : ""; if (b.Focus) b.Leave = r.Next(1, 200);
          for (int n = 1; n <= words.Length; n += r.Next(1, 4)) { var now = done + gap + string.Join(" ", words, 0, n); bool out1 = !b.Focus; t.Live(now); t.Watch(); if (out1 && b.Way) { Interlocked.Increment(ref inAway); if (!Plain(b.Text).EndsWith(Plain(now).Substring(Math.Max(0, Plain(now).Length - 12)))) { t.Live(now); if (!Plain(b.Text).EndsWith(Plain(now).Substring(Math.Max(0, Plain(now).Length - 12)))) Interlocked.Increment(ref late); } } if (!b.Focus && ++next % 7 == 0) { b.Focus = true; if (r.Next(2) == 0) b.End(); Interlocked.Increment(ref aways); } }
          t.Live(done); t.Watch(); done += gap + final; t.Live(done); t.Watch();
        }
        int turns = 0; if (b.Focus) b.Leave = r.Next(1, 400); while (!t.Finish(done) && turns++ < 50) if (!b.Focus) { b.Focus = true; Interlocked.Increment(ref aways); if (turns < 3) b.Leave = r.Next(1, 300); }
        if (b.Text != pre + done || t.Bad || t.Gone || t.Frozen) { if (Interlocked.Increment(ref lost) < 4) Console.WriteLine("     seed " + seed + " gone " + t.Gone + " frozen " + t.Frozen + " bad " + t.Bad + " got " + b.Text.Length + " want " + (pre + done).Length); }
      }
    }
    // My own letters still on their way must not look like "you sent the message".
    static void Slow() {
      var l = new List<Thread>(); foreach (var one in new[] { 0.3, 1.0, 2.5 }) { var ms = one; var th = new Thread(delegate() { var r = new Random(7); var say = Say(r, 260, true); var b = new SlowSim(ms); var t = new Typist(b); t.Live(Plain(say).Substring(0, 700)); t.Watch(); t.Live(Plain(say)); t.Watch(); t.Update(say); t.Watch(); lock (l) Is("slow box (" + ms + " ms a key), " + say.Length + " letters", t.Gone + " " + t.Frozen + " " + (b.Done() == say), "False False True"); }); th.Start(); l.Add(th); } foreach (var th in l) th.Join();
      var c = new SlowSim(1.5); var q = new Typist(c); q.Live(Say(new Random(3), 60, true)); q.Watch(); c.Done(); c.Text = ""; q.Watch(); Is("really sent is still noticed", q.Gone.ToString(), "True");
    }
    static int bad; static void Is(string n, string got, string want) { Console.WriteLine((got == want ? "ok   " : "BAD  ") + n + (got == want ? "" : " got '" + got + "' want '" + want + "'")); if (got != want) bad++; }
    static int Main() {
      var b = new Sim(); var t = new Typist(b); t.Update("hello"); t.Update("hello there my"); t.Update("Hello, they're mine."); Is("live and corrected", b.Text, "Hello, they're mine.");
      b = new Sim { Text = "old text" }; t = new Typist(b); t.Update("new words"); Is("after old text", b.Text, "old text new words"); t.Undo(); Is("cancel keeps old text", b.Text, "old text");
      b = new Sim(); t = new Typist(b); t.Update("this was said before enter"); b.Text = ""; t.Watch(); Is("sent -> stops", t.Gone.ToString(), "True"); t.Update("this was said before enter and more"); Is("nothing typed after sending", b.Text, "");
      b = new Sim(); t = new Typist(b); t.Update("this was said before enter"); b.Text = "a new thing I typed"; t.Watch(); Is("sent, then typed something else", t.Gone + " " + b.Text, "True a new thing I typed");
      b = new Sim(); t = new Typist(b); t.Update("send the file to Harsh"); b.Text = "send the big file to Harsh"; t.Watch(); Is("own edit -> only adds", t.Gone + " " + t.Frozen, "False True"); t.Update("send the file to Harsh today"); Is("adds the rest", b.Text, "send the big file to Harsh today");
      b = new Sim(); t = new Typist(b); t.Update("yes"); b.Text = ""; t.Watch(); Is("one word, sent", t.Gone.ToString(), "True");
      b = new Sim(); t = new Typist(b); t.Update("one"); b.Focus = false; Is("not in front -> waits", t.Update("one two") + b.Text, "Falseone"); b.Focus = true; t.Update("one two three"); Is("back in front", b.Text, "one two three");
      // Let go = send: as said, with the last words that came late.
      Is("as said: Claude's rewording is not used", Typist.AsSaid("so um can you look at the file and tell me what is wrong with it", "Can you look at the file and tell me what's wrong with it?"), "so um can you look at the file and tell me what is wrong with it");
      Is("as said: the last words that came late are there", Typist.AsSaid("so i think we should like go there on mon", "I think we should go there on Monday, before lunch."), "so i think we should like go there on Monday, before lunch.");
      Is("as said: same words, only more", Typist.AsSaid("hello the", "Hello there, my friend."), "hello there, my friend."); Is("as said: one word", Typist.AsSaid("yes", "Yes."), "yes"); Is("as said: a short one", Typist.AsSaid("gonna check it", "I'm going to check it.") + "|" + Typist.AsSaid("wanna see it tomo", "I want to see it tomorrow."), "gonna check it|wanna see it tomorrow."); Is("as said: nothing on the screen yet", Typist.AsSaid("", "Hello."), "Hello.");
      Is("as said: the final text is empty or shorter", Typist.AsSaid("one two three four", "") + "|" + Typist.AsSaid("one two three four", "One two three."), "one two three four|one two three four"); Is("as said: a repeated phrase loses nothing", Typist.AsSaid("go on and on and on", "Go on and on and on and on."), "go on and on and on and on.");
      Is("as said: nothing in common", Typist.AsSaid("aa bb cc dd", "Xx yy zz ww vv uu."), "Xx yy zz ww vv uu.");
      { int off = 0; for (int seed = 0; seed < 4000; seed++) { var r = new Random(seed); var say = Say(r, r.Next(1, seed % 2 == 0 ? 12 : 200), false).Split(' '); int cut = Math.Max(0, say.Length - r.Next(0, 9)); var tidy = new List<string>(); for (int i = 0; i < say.Length; i++) if (i >= cut || r.Next(12) > 0) tidy.Add(i < cut && r.Next(15) == 0 ? "other" : say[i]); var got = Typist.AsSaid(string.Join(" ", say, 0, cut), string.Join(" ", tidy.ToArray()) + "."); if (!Letters(got).EndsWith(Letters(string.Join(" ", say, cut, say.Length - cut)))) off++; } Is("as said: 4000 reworded talks keep their last words", off.ToString(), "0"); }
      // What was reported on 26 Dec 2026: at a pause Claude takes the last words away for a moment.
      string said = "Hello there, can you hear me? So this is a test and it's a test on how it is working", tail = " and thank you very much.";
      b = new Sim(); t = new Typist(b); t.Live(said + tail); b.Low = 999; t.Live(said); t.Live(said + "."); Is("a pause takes nothing away", b.Text, said + tail); t.Live(said + tail + " Next"); Is("goes on after the pause", b.Text, said + tail + " Next"); Is("nothing was erased", (b.Low >= (said + tail).Length).ToString(), "True"); t.Update(said + tail); Is("the end is exact", b.Text, said + tail);
      b = new Sim(); t = new Typist(b); t.Live("so I scream"); t.Live("so ice cream"); Is("small corrections while speaking", b.Text, "so ice cream"); t.Live(""); Is("an empty screen changes nothing", b.Text, "so ice cream");
      b = new Sim(); t = new Typist(b); t.Live("send this to the whole team"); b.Text = ""; t.Watch(); t.Next(); t.Finish(t.Rest("Send this to the whole team, and call me tomorrow.")); Is("sent while speaking: the last words are kept", b.Text, "and call me tomorrow.");
      b = new Sim(); t = new Typist(b); t.Live("send this to the whole team"); b.Text = ""; t.Watch(); t.Next(); t.Finish(t.Rest("Send this to the whole team.")); Is("sent, and nothing was missing", b.Text, "");
      b = new Sim(); t = new Typist(b); t.Live("we meet on monday in the office"); b.Text = "we meet on FRIDAY in the office"; t.Watch(); t.Live("we meet on monday in the"); t.Live("We meet on Monday, in the office, and bring"); t.Finish("We meet on Monday, in the office, and bring the notes."); Is("your own edit stays, no word lost or doubled", b.Text, "we meet on FRIDAY in the office, and bring the notes.");
      b = new Sim { Way = true }; t = new Typist(b); t.Live("this part is for the first chat"); string chatA = b.Text; b.Text = "draft in B"; b.Moved = true; t.Watch(); Is("another chat is noticed", t.Gone + " " + b.Same(), "True False"); t.Next(); t.Live(t.Rest("This part is for the first chat, and this one")); t.Live(t.Rest("This part is for the first chat")); t.Finish(t.Rest("This part is for the first chat, and this one is for the second.")); Is("goes on in the other chat", chatA + "|" + b.Text, "this part is for the first chat|draft in B and this one is for the second.");
      b = new Sim { Way = true, Text = "Note:" }; t = new Typist(b); t.Live("one two three"); b.Focus = false; t.Live("one two three four five"); Is("another window in front: the words still come", b.Text, "Note: one two three four five"); t.Live("one two three"); Is("a pause there takes nothing away", b.Text, "Note: one two three four five"); t.Finish("One, two, three, four, five."); Is("the end there is exact", b.Text, "Note: One, two, three, four, five.");
      b = new Sim { Way = true }; t = new Typist(b); t.Live("we meet on monday at ten"); b.Text = "we meet on FRIDAY at ten"; t.Watch(); b.Focus = false; t.Live("we meet on monday at ten in the office"); t.Finish("We meet on Monday at ten in the office, all of us."); Is("your own edit stays there too", b.Text, "we meet on FRIDAY at ten in the office, all of us.");
      var jobs = new List<Thread> { new Thread(Talks), new Thread(Slow) }; for (int part = 0; part < 24; part++) { int p = part; jobs.Add(new Thread(delegate() { Away(p); })); } foreach (var j in jobs) j.Start(); foreach (var j in jobs) j.Join();
      Is("240 talks with a window switch at any moment: every word is there", lost.ToString(), "0"); Is("and they come in while you are away", late.ToString(), "0"); Console.WriteLine("     (" + aways + " switches, " + inAway + " looks while away)");
      Console.WriteLine(bad + " bad"); return bad;
    }
  }
}
