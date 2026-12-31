using System;
using System.Runtime.InteropServices;
using System.Text;

namespace CCVoiceButton {
  static class N {
    public const int SW_HIDE = 0;
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO { public int cb; public string r1, desktop, title; public int x, y, cx, cy, cchX, cchY, fill, flags; public short show, cbR2; public IntPtr r2, hIn, hOut, hErr; }
    [StructLayout(LayoutKind.Sequential)] public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int pid, tid; }
    [StructLayout(LayoutKind.Sequential)] public struct COORD { public short X, Y; public COORD(int x, int y) { X = (short)x; Y = (short)y; } }
    [StructLayout(LayoutKind.Sequential)] public struct SMALL_RECT { public short L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct CSBI { public COORD size, cursor; public short attr; public SMALL_RECT win; public COORD max; }
    [StructLayout(LayoutKind.Explicit)] public struct INPUT_RECORD { [FieldOffset(0)] public short type; [FieldOffset(4)] public int down; [FieldOffset(8)] public short repeat; [FieldOffset(10)] public short vk; [FieldOffset(12)] public short scan; [FieldOffset(14)] public char ch; [FieldOffset(16)] public int ctrl; }
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32", SetLastError = true)] public static extern int ResumeThread(IntPtr h);
    [DllImport("kernel32", SetLastError = true)] public static extern bool AttachConsole(int pid);
    [DllImport("kernel32", SetLastError = true)] public static extern bool FreeConsole();
    [DllImport("kernel32")] public static extern IntPtr GetConsoleWindow();
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr CreateFileW(string n, uint acc, int share, IntPtr sa, int disp, int fl, IntPtr t);
    [DllImport("kernel32", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32", SetLastError = true)] public static extern bool GetConsoleScreenBufferInfo(IntPtr h, out CSBI i);
    [DllImport("kernel32", SetLastError = true)] public static extern bool SetConsoleScreenBufferSize(IntPtr h, COORD c);
    [DllImport("kernel32", SetLastError = true)] public static extern bool SetConsoleWindowInfo(IntPtr h, bool abs, ref SMALL_RECT r);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool ReadConsoleOutputCharacterW(IntPtr h, [Out] char[] b, int n, COORD at, out int read);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool WriteConsoleInputW(IntPtr h, INPUT_RECORD[] r, int n, out int w);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct FONT { public int cb, n; public short X, Y; public int fam, weight; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string face; }
    [DllImport("kernel32", SetLastError = true)] public static extern bool SetCurrentConsoleFontEx(IntPtr h, bool max, ref FONT f);
    [DllImport("kernel32")] public static extern COORD GetLargestConsoleWindowSize(IntPtr h);
    [DllImport("kernel32", SetLastError = true)] public static extern bool SetConsoleCtrlHandler(IntPtr h, bool add);
    [DllImport("kernel32", SetLastError = true)] public static extern bool TerminateProcess(IntPtr h, int code);
    [DllImport("kernel32", SetLastError = true)] public static extern int WaitForSingleObject(IntPtr h, int ms);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr CreateJobObjectW(IntPtr sa, string n);
    [DllImport("kernel32")] public static extern bool SetInformationJobObject(IntPtr j, int cls, byte[] info, int len);
    [DllImport("kernel32")] public static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);

    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; public int pad1, pad2; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public int type; public KEYBDINPUT ki; }
    [DllImport("user32", SetLastError = true)] public static extern int SendInput(int n, INPUT[] i, int size);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, int mod, int vk);
    [DllImport("user32", SetLastError = true)] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, int which);
    public delegate void Happened(IntPtr hook, int what, IntPtr h, int obj, int child, int thread, int time);
    [DllImport("user32")] public static extern IntPtr SetWinEventHook(int from, int to, IntPtr mod, Happened f, int pid, int tid, int flags);
    [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] public static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int how);
    [DllImport("gdi32")] public static extern int GetDIBits(IntPtr dc, IntPtr bmp, int first, int lines, [Out] int[] bits, int[] head, int use);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, int kind);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("oleacc")] public static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern bool SystemParametersInfo(int a, int p, ref int v, int f);
  }
}
