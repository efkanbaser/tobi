using System;
using System.Runtime.InteropServices;
using System.Text;
using Godot;

namespace Tobi;

public sealed class WindowsPlatform : IPlatform
{
    const int GwlStyle = -16, GwlExStyle = -20;
    const long WsExToolWindow = 0x80, WsExAppWindow = 0x40000, WsExNoActivate = 0x08000000, WsExLayered = 0x80000, WsExTransparent = 0x20;
    const int SwHide = 0, SwShowNoActivate = 4, VkLButton = 0x01;
    const uint LwaAlpha = 0x2, SwpNoSize = 0x1, SwpNoMove = 0x2, SwpNoActivate = 0x10;
    static readonly IntPtr HwndTopmost = new(-1);
    const int DwmaCloaked = 14, DwmaExtendedFrameBounds = 9;
    const uint WmInput = 0x00FF;
    const uint RidevRemove = 0x1, RidevInputSink = 0x100;

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    const uint RidInput = 0x10000003, RimTypeKeyboard = 1;

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER
    {
        public uint dwType, dwSize;
        public IntPtr hDevice, wParam;
    }

    // RAWINPUT with its keyboard part; as large as the largest kind of input, a mouse message (8 bytes more than a key).
    [StructLayout(LayoutKind.Sequential)]
    struct RAWKEYINPUT
    {
        public RAWINPUTHEADER header;
        public ushort MakeCode, Flags, Reserved, VKey;
        public uint Message, ExtraInformation;
        public ulong Padding;
    }

    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr input, uint command, out RAWKEYINPUT data, ref uint size, uint headerSize);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    static extern bool SetLayeredWindowAttributes(IntPtr window, uint colorKey, byte alpha, uint flags);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr window);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window, out RECT rect);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int GetClassNameW(IntPtr window, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ushort RegisterClassExW(ref WNDCLASSEXW windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandleW(string moduleName);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int state);

    // Static and GC-rooted: native code keeps calling this for the lifetime of the process.
    static readonly WndProcDelegate KeyWatchProc = KeyWatchWndProc;
    static WindowsPlatform watcher;

    IntPtr keyWindow;
    bool classRegistered;
    bool warned;

    public string Name => "Windows";

    public event Action<int, bool> KeyActivity;
    public bool ReadKeys { get; set; }

    public void PrepareWindow(Window window)
    {
        try
        {
            long handle = DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, window.GetWindowId());
            var h = new IntPtr(handle);
            if (h == IntPtr.Zero) return;
            long style = GetWindowLongPtr(h, GwlExStyle).ToInt64();
            long updated = (style | WsExToolWindow | WsExNoActivate) & ~WsExAppWindow;
            if (updated == style) return;
            // The taskbar button only disappears once the window is hidden and shown again.
            ShowWindow(h, SwHide);
            SetWindowLongPtr(h, GwlExStyle, new IntPtr(updated));
            ShowWindow(h, SwShowNoActivate);
        }
        catch (Exception error)
        {
            GD.PushWarning("Could not hide the window from the taskbar: " + error.Message);
        }
    }

    static IntPtr HandleOf(Window window) =>
        new(DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, window.GetWindowId()));

    public bool SetClickThrough(Window window, bool through)
    {
        try
        {
            IntPtr h = HandleOf(window);
            if (h == IntPtr.Zero) return false;
            long style = GetWindowLongPtr(h, GwlExStyle).ToInt64();
            // Only a layered window can let clicks through. It stays layered (fully opaque as a whole: its own transparency is untouched).
            long updated = through ? style | WsExLayered | WsExTransparent : (style | WsExLayered) & ~WsExTransparent;
            if (updated == style) return true;
            SetWindowLongPtr(h, GwlExStyle, new IntPtr(updated));
            if ((style & WsExLayered) == 0 && !SetLayeredWindowAttributes(h, 0, 255, LwaAlpha))
            {
                SetWindowLongPtr(h, GwlExStyle, new IntPtr(style));
                return false;
            }
            return true;
        }
        catch (Exception error)
        {
            GD.PushWarning("Could not change how the window takes clicks: " + error.Message);
            return false;
        }
    }

    public bool BringToTop(Window window)
    {
        try
        {
            IntPtr h = HandleOf(window);
            return h != IntPtr.Zero && SetWindowPos(h, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public Image CaptureScreen(Rect2I area)
    {
        // Godot shifts screen coordinates when a monitor lies left of or above the primary one.
        if (!OperatingSystem.IsWindows() || !GetCursorPos(out POINT cursor)) return null;
        Vector2I offset = new Vector2I(cursor.X, cursor.Y) - DisplayServer.MouseGetPosition();
        return WindowsDesktopIcons.Capture(new Rect2I(area.Position + offset, area.Size));
    }

    public IDesktopIcons OpenDesktopIcons(out string error)
    {
        if (!OperatingSystem.IsWindows())
        {
            error = "Tidying up is not available on this system yet.";
            return null;
        }
        try
        {
            error = string.Empty;
            return new WindowsDesktopIcons();
        }
        catch (Exception failure)
        {
            error = failure.Message;
            return null;
        }
    }

    public bool? IsLeftButtonDown() => (GetAsyncKeyState(VkLButton) & 0x8000) != 0;

    public void Poll() { }

    public OsWindow? ForegroundWindow()
    {
        try
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return null;
            GetWindowThreadProcessId(h, out uint pid);
            return new OsWindow(h.ToInt64(), pid == (uint)System.Environment.ProcessId);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public Rect2I? PerchFrame(long id)
    {
        try
        {
            var h = new IntPtr(id);
            if (h == IntPtr.Zero) return null;
            if (!IsWindowVisible(h) || IsIconic(h) || IsZoomed(h)) return null;

            long style = GetWindowLongPtr(h, GwlStyle).ToInt64();
            if ((style & 0xC00000) != 0xC00000 && (style & 0x40000) == 0) return null;
            long exStyle = GetWindowLongPtr(h, GwlExStyle).ToInt64();
            if ((exStyle & WsExToolWindow) != 0) return null;

            if (DwmGetWindowAttribute(h, DwmaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return null;

            var name = new StringBuilder(256);
            if (GetClassNameW(h, name, name.Capacity) > 0)
            {
                string cls = name.ToString();
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd")
                    return null;
            }

            RECT r;
            if (DwmGetWindowAttribute(h, DwmaExtendedFrameBounds, out r, Marshal.SizeOf<RECT>()) != 0)
            {
                if (!GetWindowRect(h, out r)) return null;
            }

            if (!GetCursorPos(out POINT cursor)) return null;
            Vector2I mouse = DisplayServer.MouseGetPosition();
            int offsetX = cursor.X - mouse.X;
            int offsetY = cursor.Y - mouse.Y;
            int left = r.Left - offsetX;
            int top = r.Top - offsetY;
            return new Rect2I(left, top, r.Right - r.Left, r.Bottom - r.Top);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public bool WatchKeyboard(bool on)
    {
        try
        {
            if (on)
            {
                if (!EnsureKeyWindow()) return false;
                var device = new RAWINPUTDEVICE
                {
                    usUsagePage = 1,
                    usUsage = 6,
                    dwFlags = RidevInputSink,
                    hwndTarget = keyWindow,
                };
                return RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
            }
            else
            {
                var device = new RAWINPUTDEVICE
                {
                    usUsagePage = 1,
                    usUsage = 6,
                    dwFlags = RidevRemove,
                    hwndTarget = IntPtr.Zero,
                };
                RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
                return false;
            }
        }
        catch (Exception error)
        {
            WarnOnce("Could not watch keyboard activity: " + error.Message);
            return false;
        }
    }

    bool EnsureKeyWindow()
    {
        if (keyWindow != IntPtr.Zero) return true;
        IntPtr instance = GetModuleHandleW(null);
        if (!classRegistered)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(KeyWatchProc),
                hInstance = instance,
                lpszClassName = "TobiKeyWatch",
            };
            ushort atom = RegisterClassExW(ref windowClass);
            // Error 1410 means the class already exists, which is fine.
            if (atom == 0 && Marshal.GetLastWin32Error() != 1410)
            {
                WarnOnce("Could not register the keyboard watch window class.");
                return false;
            }
            classRegistered = true;
        }
        watcher = this;
        keyWindow = CreateWindowExW(0, "TobiKeyWatch", "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, instance, IntPtr.Zero);
        if (keyWindow == IntPtr.Zero)
        {
            WarnOnce("Could not create the keyboard watch window.");
            return false;
        }
        return true;
    }

    // Which physical key it was. Nothing of it is kept.
    static bool ReadKey(IntPtr input, out int scan, out bool down)
    {
        scan = -1;
        down = false;
        uint size = (uint)Marshal.SizeOf<RAWKEYINPUT>();
        uint got = GetRawInputData(input, RidInput, out RAWKEYINPUT data, ref size, (uint)Marshal.SizeOf<RAWINPUTHEADER>());
        if (got == 0 || got == uint.MaxValue || data.header.dwType != RimTypeKeyboard) return false;
        // Codes that only accompany another key (and the overrun code) are no key of their own.
        if (data.MakeCode == 0 || data.MakeCode == 0xFF || data.VKey == 0xFF || (data.Flags & 4) != 0) return false;
        bool extended = (data.Flags & 2) != 0;
        if (extended && (data.MakeCode == 0x2A || data.MakeCode == 0x36)) return false;
        scan = data.MakeCode + (extended ? 0xE000 : 0);
        down = (data.Flags & 1) == 0;
        return true;
    }

    static IntPtr KeyWatchWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmInput)
        {
            try
            {
                WindowsPlatform me = watcher;
                // Without permission this is a notification only: the key data is not fetched.
                if (me is { ReadKeys: false }) me.KeyActivity?.Invoke(-1, true);
                else if (me != null && ReadKey(lParam, out int scan, out bool down)) me.KeyActivity?.Invoke(scan, down);
            }
            catch (Exception)
            {
            }
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    void WarnOnce(string text)
    {
        if (warned) return;
        warned = true;
        GD.PushWarning(text);
    }

    public double? SystemIdleSeconds()
    {
        try
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return null;
            // dwTime is a 32-bit tick count that wraps every 49.7 days: compare with the low 32 bits of the current tick count.
            uint idleMs = unchecked((uint)System.Environment.TickCount64 - info.dwTime);
            return idleMs / 1000.0;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- start with Windows

    static readonly IntPtr CurrentUser = new(unchecked((int)0x80000001));
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Tobi";
    const uint TextValue = 1, AnyText = 0x2;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegGetValueW(IntPtr root, string key, string name, uint flags, IntPtr type, StringBuilder data, ref uint bytes);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegSetKeyValueW(IntPtr root, string key, string name, uint type, string data, uint bytes);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegDeleteKeyValueW(IntPtr root, string key, string name);

    static string RunCommand => "\"" + OS.GetExecutablePath().Replace('/', '\\') + "\" --autostart";

    /// <summary>The entry of this very tobi.exe among the programs Windows starts for this user (an older copy does not count).</summary>
    public bool? StartsWithSystem
    {
        get
        {
            if (OS.HasFeature("editor")) return null;
            try
            {
                var text = new StringBuilder(2048);
                uint bytes = (uint)text.Capacity * 2;
                return RegGetValueW(CurrentUser, RunKey, RunName, AnyText, IntPtr.Zero, text, ref bytes) == 0
                    && string.Equals(text.ToString(), RunCommand, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public bool SetStartsWithSystem(bool on)
    {
        try
        {
            if (!on)
            {
                int gone = RegDeleteKeyValueW(CurrentUser, RunKey, RunName);
                return gone is 0 or 2;   // 2: there was none
            }
            string command = RunCommand;
            return RegSetKeyValueW(CurrentUser, RunKey, RunName, TextValue, command, (uint)(command.Length + 1) * 2) == 0;
        }
        catch (Exception error)
        {
            WarnOnce("Could not change the start with Windows: " + error.Message);
            return false;
        }
    }

    public bool IsQuietTime()
    {
        try
        {
            if (SHQueryUserNotificationState(out int state) != 0) return false;
            return state == 1 || state == 2 || state == 3 || state == 4 || state == 7;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
