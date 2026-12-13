using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GHelper.Helpers
{
    public static class GlobalMouseHook
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCHITTEST = 0x0084;
        private const int HTHSCROLL = 6;
        private const int HTVSCROLL = 7;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private static LowLevelMouseProc? _proc;
        private static IntPtr _hookId = IntPtr.Zero;
        private static readonly object _lock = new();

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            IntPtr wParam,
            IntPtr lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        public static volatile int ScrollDirection = 0; // +1 for up, -1 for down
        private static long _lastScrollTimestamp = 0;
        public static long LastScrollTimestamp => Interlocked.Read(ref _lastScrollTimestamp);

        private static long _lastScrollbarClickTimestamp = 0;
        public static long LastScrollbarClickTimestamp => Interlocked.Read(ref _lastScrollbarClickTimestamp);

        public static void Start()
        {
            lock (_lock)
            {
                if (_hookId != IntPtr.Zero) return;

                _proc = HookCallback;
                using var curProcess = Process.GetCurrentProcess();
                using var curModule = curProcess.MainModule;
                IntPtr hMod = curModule != null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;

                _hookId = SetWindowsHookEx(WH_MOUSE_LL, _proc, hMod, 0);
                if (_hookId == IntPtr.Zero)
                {
                    Logger.WriteLine("[GlobalMouseHook] Failed to set low-level mouse hook");
                }
                else
                {
                    Logger.WriteLine("[GlobalMouseHook] Started mouse wheel tracking");
                }
            }
        }

        public static void Stop()
        {
            lock (_lock)
            {
                if (_hookId != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(_hookId);
                    _hookId = IntPtr.Zero;
                    _proc = null;
                    ScrollDirection = 0;
                    Interlocked.Exchange(ref _lastScrollTimestamp, 0);
                    Interlocked.Exchange(ref _lastScrollbarClickTimestamp, 0);
                    Logger.WriteLine("[GlobalMouseHook] Stopped mouse wheel tracking");
                }
            }
        }

        private static bool IsScrollbarClick(POINT pt)
        {
            try
            {
                IntPtr hWnd = WindowFromPoint(pt);
                if (hWnd == IntPtr.Zero) return false;

                // 1. Direct Win32 Non-Client Hit Test (HTHSCROLL=6, HTVSCROLL=7)
                IntPtr lParam = (IntPtr)((pt.y << 16) | (pt.x & 0xFFFF));
                if (SendMessageTimeout(hWnd, WM_NCHITTEST, IntPtr.Zero, lParam, SMTO_ABORTIFHUNG, 25, out IntPtr hitResult) != IntPtr.Zero)
                {
                    int hit = hitResult.ToInt32();
                    if (hit == HTHSCROLL || hit == HTVSCROLL)
                        return true;
                }

                // 2. Win32 ScrollBar Control Class Name
                var sb = new StringBuilder(32);
                if (GetClassName(hWnd, sb, sb.Capacity) > 0 && sb.ToString().Equals("ScrollBar", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // 3. Client-area scrollbar gutter check (right edge vertical scroll zone)
                if (GetWindowRect(hWnd, out RECT rect))
                {
                    int winWidth = rect.Right - rect.Left;
                    int winHeight = rect.Bottom - rect.Top;
                    if (winWidth > 60 && winHeight > 60)
                    {
                        int scrollWidth = Math.Max(22, SystemInformation.VerticalScrollBarWidth + 6);
                        if (pt.x >= rect.Right - scrollWidth && pt.x <= rect.Right && pt.y >= rect.Top && pt.y <= rect.Bottom)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // Suppress any non-critical hit test exceptions
            }

            return false;
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                if (wParam == (IntPtr)WM_LBUTTONDOWN || wParam == (IntPtr)WM_NCLBUTTONDOWN)
                {
                    try
                    {
                        MSLLHOOKSTRUCT hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                        if (IsScrollbarClick(hookStruct.pt))
                        {
                            Interlocked.Exchange(ref _lastScrollbarClickTimestamp, Stopwatch.GetTimestamp());
                        }
                    }
                    catch
                    {
                    }
                }
                else if (wParam == (IntPtr)WM_MOUSEWHEEL)
                {
                    try
                    {
                        MSLLHOOKSTRUCT hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                        short delta = (short)((hookStruct.mouseData >> 16) & 0xFFFF);
                        if (delta > 0)
                        {
                            ScrollDirection = 1;
                            Interlocked.Exchange(ref _lastScrollTimestamp, Stopwatch.GetTimestamp());
                        }
                        else if (delta < 0)
                        {
                            ScrollDirection = -1;
                            Interlocked.Exchange(ref _lastScrollTimestamp, Stopwatch.GetTimestamp());
                        }
                    }
                    catch
                    {
                        // Ignore parsing errors inside hook callback
                    }
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
    }
}
