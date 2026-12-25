// Checks of the typing rules on a simulated box: build with "build-test.cmd", nothing appears on screen.
using System;
namespace CCVoiceButton {
  class Sim : IBox { public string Text = ""; public bool Focus = true; public bool Focused() { return Focus; } public string Value() { return Text; } public void Edit(int b, string a) { Text = Text.Substring(0, Text.Length - b) + a; } }
  static class Test {
    static int bad; static void Is(string n, string got, string want) { Console.WriteLine((got == want ? "ok   " : "BAD  ") + n + (got == want ? "" : " got '" + got + "' want '" + want + "'")); if (got != want) bad++; }
    static int Main() {
      var b = new Sim(); var t = new Typist(b); t.Update("hello"); t.Update("hello there my"); t.Update("Hello, they're mine."); Is("live and corrected", b.Text, "Hello, they're mine.");
      b = new Sim { Text = "old text" }; t = new Typist(b); t.Update("new words"); Is("after old text", b.Text, "old text new words"); t.Undo(); Is("cancel keeps old text", b.Text, "old text");
      b = new Sim(); t = new Typist(b); t.Update("this was said before enter"); b.Text = ""; t.Watch(); Is("sent -> stops", t.Gone.ToString(), "True"); t.Update("this was said before enter and more"); Is("nothing typed after sending", b.Text, "");
      b = new Sim(); t = new Typist(b); t.Update("this was said before enter"); b.Text = "a new thing I typed"; t.Watch(); Is("sent, then typed something else", t.Gone + " " + b.Text, "True a new thing I typed");
      b = new Sim(); t = new Typist(b); t.Update("send the file to Harsh"); b.Text = "send the big file to Harsh"; t.Watch(); Is("own edit -> only adds", t.Gone + " " + t.Frozen, "False True"); t.Update("send the file to Harsh today"); Is("adds the rest", b.Text, "send the big file to Harsh today");
      b = new Sim(); t = new Typist(b); t.Update("yes"); b.Text = ""; t.Watch(); Is("one word, sent", t.Gone.ToString(), "True");
      b = new Sim(); t = new Typist(b); t.Update("one"); b.Focus = false; Is("not in front -> waits", t.Update("one two") + b.Text, "Falseone"); b.Focus = true; t.Update("one two three"); Is("back in front", b.Text, "one two three");
      Console.WriteLine(bad + " bad"); return bad;
    }
  }
}
