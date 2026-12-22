using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Godot;

namespace Tobi;

/// <summary>
/// Desktop icons through the desktop's shell folder view, the view Explorer draws. Port of legacy-windows
/// Shell.cs (positions), DragImage.cs (icon images) and Paw.cs (wallpaper backdrop). Only icon positions
/// change: files are never touched.
/// Coordinates: Explorer positions are relative to the top-left corner of the virtual screen (all monitors).
/// WindowsPlatform's conversion: Win32 point = Godot point + offset, offset = GetCursorPos - MouseGetPosition.
/// So Godot = Explorer + virtualOrigin - offset, and Explorer = Godot + offset - virtualOrigin.
/// The offset is sampled once per public call, so both sides of a conversion come from the same moment.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class WindowsDesktopIcons : IDesktopIcons
{
    const string ThisPcId = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    const string RecycleBinId = "::{645FF040-5081-101B-9F08-00AA002F954E}";
    const uint SigdnDesktopAbsoluteParsing = 0x80028000;
    const uint SigdnNormalDisplay = 0;
    const uint SvgioAllView = 2;
    const uint SvsiPositionItem = 0x80;
    const uint LayoutFlagsMask = 5;
    const uint SiigbfInCacheOnly = 0x10;
    const uint SiigbfIconOnly = 0x4;
    const uint SpiGetDeskWallpaper = 0x73;
    const int ColorDesktop = 1;
    const int SmXVirtualScreen = 76;
    const int SmYVirtualScreen = 77;
    const uint CoInitApartmentThreaded = 2;
    const int ShellWindowsDesktop = 8;
    const int SwfoNeedDispatch = 1;
    const int BitmapHeaderSize = 40;
    const int MaxIconBitmap = 2048;

    static readonly Guid ShellWindowsClsid = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    static readonly Guid ShellBrowserService = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
    static bool comReady;

    readonly List<DesktopIcon> icons = new List<DesktopIcon>();
    readonly List<IntPtr> pidls = new List<IntPtr>();
    readonly List<object> refs = new List<object>();
    Vector2I virtualOrigin;
    int iconSize;
    Vector2I pitch;
    Rect2I iconArea;
    IView view;
    bool disposed;

    bool wallpaperTried;
    Image wallpaper;
    byte[] coverBytes;
    int coverWidth;
    int coverHeight;
    int coverOffsetX;
    int coverOffsetY;
    Vector2I coverFor;

    // Opens a snapshot of the desktop. Throws InvalidOperationException with a short English reason.
    public WindowsDesktopIcons()
    {
        try
        {
            EnsureCom();
            var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(ShellWindowsClsid));
            refs.Add(windows);
            object location = 0;
            object root = null;
            object dispatch;
            windows.FindWindowSW(ref location, ref root, ShellWindowsDesktop, out _, SwfoNeedDispatch, out dispatch);
            if (dispatch == null) throw new InvalidOperationException("Windows did not give access to the desktop.");
            refs.Add(dispatch);

            Guid browserService = ShellBrowserService;
            Guid browserIid = typeof(IBrowser).GUID;
            IBrowser browser;
            ((IService)dispatch).QueryService(ref browserService, ref browserIid, out browser);
            if (browser == null) throw new InvalidOperationException("Windows did not give access to the desktop view.");
            refs.Add(browser);

            object shell;
            browser.QueryActiveShellView(out shell);
            if (shell == null) throw new InvalidOperationException("Windows did not give access to the desktop view.");
            refs.Add(shell);
            view = (IView)shell;

            view.GetSize(out _, out int logical);
            iconSize = (int)Math.Round(logical * (double)GetDpiForSystem() / 96.0);
            view.Spacing(out Vector2I spacing);
            pitch = spacing;
            virtualOrigin = new Vector2I(GetSystemMetrics(SmXVirtualScreen), GetSystemMetrics(SmYVirtualScreen));
            iconArea = DisplayServer.ScreenGetUsableRect(DisplayServer.GetPrimaryScreen());

            Vector2I offset = CursorOffset();
            view.Count(SvgioAllView, out int count);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < count; j++)
            {
                view.Item(j, out IntPtr pidl);
                pidls.Add(pidl);
                SHGetNameFromIDList(pidl, SigdnDesktopAbsoluteParsing, out string id);
                SHGetNameFromIDList(pidl, SigdnNormalDisplay, out string name);
                if (string.IsNullOrEmpty(id) || !seen.Add(id))
                    throw new InvalidOperationException("Two desktop icons could not be told apart.");
                view.Position(pidl, out Vector2I explorerAt);
                icons.Add(new DesktopIcon
                {
                    Id = id,
                    Name = name,
                    Kind = KindOf(id),
                    IsThisPc = string.Equals(id, ThisPcId, StringComparison.OrdinalIgnoreCase),
                    IsRecycleBin = string.Equals(id, RecycleBinId, StringComparison.OrdinalIgnoreCase),
                    Position = ToGodot(explorerAt, offset),
                });
            }
        }
        catch (Exception failure)
        {
            Dispose();
            if (failure is InvalidOperationException) throw;
            throw new InvalidOperationException("Could not read the desktop icons: " + failure.Message, failure);
        }
    }

    public IReadOnlyList<DesktopIcon> Icons => icons;

    public int IconSize => iconSize;

    public Vector2I Pitch => pitch;

    public Rect2I IconArea => iconArea;

    public Vector2I PositionOf(int index)
    {
        EnsureOpen();
        CheckIndex(index);
        view.Position(pidls[index], out Vector2I explorerAt);
        Vector2I godot = ToGodot(explorerAt, CursorOffset());
        icons[index].Position = godot;
        return godot;
    }

    public void MoveOne(int index, Vector2I position)
    {
        EnsureOpen();
        CheckIndex(index);
        Vector2I explorerAt = ToExplorer(position, CursorOffset());
        view.SelectAndPositionItems(1, new[] { pidls[index] }, new[] { explorerAt }, SvsiPositionItem);
        icons[index].Position = position;
    }

    public void MoveAll(Vector2I[] positions)
    {
        EnsureOpen();
        if (positions == null || icons.Count == 0 || positions.Length != icons.Count)
            throw new InvalidOperationException("The number of desktop icons changed. Open the desktop again and retry.");
        Vector2I offset = CursorOffset();
        var explorerAt = new Vector2I[positions.Length];
        for (int i = 0; i < positions.Length; i++) explorerAt[i] = ToExplorer(positions[i], offset);
        view.SelectAndPositionItems((uint)explorerAt.Length, pidls.ToArray(), explorerAt, SvsiPositionItem);
        for (int i = 0; i < positions.Length; i++) icons[i].Position = positions[i];
    }

    public uint LayoutFlags
    {
        get
        {
            EnsureOpen();
            view.GetFlags(out uint flags);
            return flags & LayoutFlagsMask;
        }
    }

    public void SetLayoutFlags(uint flags)
    {
        EnsureOpen();
        uint wanted = flags & LayoutFlagsMask;
        view.SetFlags(LayoutFlagsMask, wanted);
        if (LayoutFlags != wanted)
            throw new InvalidOperationException("Windows did not change the auto arrange or align to grid setting. Check it on the desktop: right-click, View.");
    }

    public Image IconImage(int index, int size)
    {
        if (disposed || index < 0 || index >= pidls.Count || size < 1) return null;
        IImageFactory factory = null;
        IntPtr bitmap = IntPtr.Zero;
        IntPtr dc = IntPtr.Zero;
        try
        {
            Guid factoryIid = typeof(IImageFactory).GUID;
            SHCreateItemFromIDList(pidls[index], ref factoryIid, out factory);
            var requested = new Vector2I(size, size);
            // Cached thumbnails first, then the shell icon. Cloud file data is never fetched (legacy DragImage.cs).
            try
            {
                factory.GetImage(requested, SiigbfInCacheOnly, out bitmap);
            }
            catch (COMException)
            {
                factory.GetImage(requested, SiigbfIconOnly, out bitmap);
            }
            if (bitmap == IntPtr.Zero) return null;

            dc = CreateCompatibleDC(IntPtr.Zero);
            byte[] probe = BitmapHeader(0, 0, 0);
            if (GetDIBits(dc, bitmap, 0, 0, null, probe, 0) == 0) return null;
            int width = BitConverter.ToInt32(probe, 4);
            int height = Math.Abs(BitConverter.ToInt32(probe, 8));
            if (width < 1 || height < 1 || width > MaxIconBitmap || height > MaxIconBitmap) return null;

            byte[] bgra = new byte[width * height * 4];
            if (GetDIBits(dc, bitmap, 0, (uint)height, bgra, BitmapHeader(width, -height, 32), 0) != height) return null;

            // Same test as legacy DragImage.cs: a colour above its alpha means straight alpha; otherwise premultiplied.
            bool hasAlpha = false;
            bool straight = false;
            for (int k = 0; k < bgra.Length; k += 4)
            {
                int alpha = bgra[k + 3];
                if (alpha != 0) hasAlpha = true;
                if (alpha != 0 && (bgra[k] > alpha || bgra[k + 1] > alpha || bgra[k + 2] > alpha)) straight = true;
            }
            byte[] rgba = new byte[bgra.Length];
            for (int k = 0; k < bgra.Length; k += 4)
            {
                // An all-zero alpha channel is treated as opaque.
                int alpha = hasAlpha ? bgra[k + 3] : 255;
                int red = bgra[k + 2];
                int green = bgra[k + 1];
                int blue = bgra[k];
                if (hasAlpha && !straight && alpha > 0)
                {
                    red = Math.Min(255, red * 255 / alpha);
                    green = Math.Min(255, green * 255 / alpha);
                    blue = Math.Min(255, blue * 255 / alpha);
                }
                rgba[k] = (byte)red;
                rgba[k + 1] = (byte)green;
                rgba[k + 2] = (byte)blue;
                rgba[k + 3] = (byte)alpha;
            }

            int outWidth = width;
            int outHeight = height;
            if (width > size || height > size)
            {
                double scale = size / (double)Math.Max(width, height);
                outWidth = Math.Max(1, (int)Math.Round(width * scale));
                outHeight = Math.Max(1, (int)Math.Round(height * scale));
                Image scaled = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
                scaled.Resize(outWidth, outHeight, Image.Interpolation.Lanczos);
                rgba = scaled.GetData();
            }

            // Centre the icon in a transparent size x size square, as legacy DragImage.cs does.
            byte[] canvas = new byte[size * size * 4];
            int left = (size - outWidth) / 2;
            int top = (size - outHeight) / 2;
            for (int y = 0; y < outHeight; y++)
                Buffer.BlockCopy(rgba, y * outWidth * 4, canvas, ((top + y) * size + left) * 4, outWidth * 4);
            return Image.CreateFromData(size, size, false, Image.Format.Rgba8, canvas);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (dc != IntPtr.Zero) DeleteDC(dc);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (factory != null) Marshal.ReleaseComObject(factory);
        }
    }

    public Image Backdrop(Rect2I screenRect)
    {
        if (disposed || screenRect.Size.X < 1 || screenRect.Size.Y < 1) return null;
        try
        {
            int centerX = screenRect.Position.X + screenRect.Size.X / 2;
            int centerY = screenRect.Position.Y + screenRect.Size.Y / 2;
            int screen = DisplayServer.GetScreenFromRect(new Rect2(centerX, centerY, 1, 1));
            if (screen < 0 || screen >= DisplayServer.GetScreenCount()) screen = DisplayServer.GetPrimaryScreen();
            Vector2I screenOrigin = DisplayServer.ScreenGetPosition(screen);
            Vector2I screenSize = DisplayServer.ScreenGetSize(screen);

            Image source = Wallpaper();
            if (source != null) EnsureCover(source, screenSize);

            uint colour = GetSysColor(ColorDesktop);
            byte red = (byte)(colour & 0xFF);
            byte green = (byte)((colour >> 8) & 0xFF);
            byte blue = (byte)((colour >> 16) & 0xFF);

            int width = screenRect.Size.X;
            int height = screenRect.Size.Y;
            byte[] pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int k = (y * width + x) * 4;
                    int localX = screenRect.Position.X - screenOrigin.X + x;
                    int localY = screenRect.Position.Y - screenOrigin.Y + y;
                    int coverX = localX + coverOffsetX;
                    int coverY = localY + coverOffsetY;
                    if (source != null && localX >= 0 && localY >= 0 && localX < screenSize.X && localY < screenSize.Y
                        && coverX >= 0 && coverY >= 0 && coverX < coverWidth && coverY < coverHeight)
                    {
                        Buffer.BlockCopy(coverBytes, (coverY * coverWidth + coverX) * 4, pixels, k, 4);
                        continue;
                    }
                    pixels[k] = red;
                    pixels[k + 1] = green;
                    pixels[k + 2] = blue;
                    pixels[k + 3] = 255;
                }
            }
            return Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (IntPtr pidl in pidls)
            if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
        pidls.Clear();
        for (int i = refs.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(refs[i]);
        refs.Clear();
        view = null;
    }

    void EnsureOpen()
    {
        if (disposed) throw new InvalidOperationException("The desktop icons are closed. Open them again.");
    }

    void CheckIndex(int index)
    {
        if (index < 0 || index >= icons.Count) throw new ArgumentOutOfRangeException(nameof(index));
    }

    Vector2I ToGodot(Vector2I explorerAt, Vector2I offset) => explorerAt + virtualOrigin - offset;

    Vector2I ToExplorer(Vector2I godot, Vector2I offset) => godot + offset - virtualOrigin;

    // Win32 point minus Godot point, sampled now. Same approach as WindowsPlatform.PerchFrame.
    static Vector2I CursorOffset()
    {
        if (!GetCursorPos(out Vector2I cursor)) throw new InvalidOperationException("Could not read the mouse position.");
        return cursor - DisplayServer.MouseGetPosition();
    }

    static string KindOf(string id)
    {
        if (id.StartsWith("::", StringComparison.Ordinal)) return "special";
        if (Directory.Exists(id)) return "folder";
        string extension = Path.GetExtension(id);
        return extension.Length > 1 ? extension.ToLowerInvariant() : "file";
    }

    static void EnsureCom()
    {
        if (comReady) return;
        comReady = true;
        // S_OK, S_FALSE (already initialised) and RPC_E_CHANGED_MODE (another model) are all acceptable here.
        CoInitializeEx(IntPtr.Zero, CoInitApartmentThreaded);
    }

    static byte[] BitmapHeader(int width, int height, ushort bitCount)
    {
        byte[] header = new byte[BitmapHeaderSize];
        BitConverter.GetBytes(BitmapHeaderSize).CopyTo(header, 0);
        BitConverter.GetBytes(width).CopyTo(header, 4);
        BitConverter.GetBytes(height).CopyTo(header, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(header, 12);
        BitConverter.GetBytes(bitCount).CopyTo(header, 14);
        return header;
    }

    public Image CaptureScreen(Rect2I screenRect)
    {
        if (disposed) return null;
        return Capture(new Rect2I(screenRect.Position + CursorOffset(), screenRect.Size));   // Godot -> Win32 screen point
    }

    /// <summary>What the screen shows in a rectangle of Win32 screen points.</summary>
    internal static Image Capture(Rect2I screenRect)
    {
        if (screenRect.Size.X < 1 || screenRect.Size.Y < 1 || screenRect.Size.X > 4096 || screenRect.Size.Y > 4096) return null;
        int width = screenRect.Size.X;
        int height = screenRect.Size.Y;
        IntPtr screen = IntPtr.Zero, dc = IntPtr.Zero, bitmap = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            Vector2I at = screenRect.Position;
            screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return null;
            dc = CreateCompatibleDC(screen);
            bitmap = CreateCompatibleBitmap(screen, width, height);
            if (dc == IntPtr.Zero || bitmap == IntPtr.Zero) return null;
            old = SelectObject(dc, bitmap);
            if (!BitBlt(dc, 0, 0, width, height, screen, at.X, at.Y, SrcCopy | CaptureBlt)) return null;
            SelectObject(dc, old);
            old = IntPtr.Zero;
            byte[] bgra = new byte[width * height * 4];
            if (GetDIBits(dc, bitmap, 0, (uint)height, bgra, BitmapHeader(width, -height, 32), 0) != height) return null;
            for (int k = 0; k < bgra.Length; k += 4)
            {
                (bgra[k], bgra[k + 2]) = (bgra[k + 2], bgra[k]);
                bgra[k + 3] = 255;
            }
            return Image.CreateFromData(width, height, false, Image.Format.Rgba8, bgra);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (old != IntPtr.Zero) SelectObject(dc, old);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
        }
    }

    // Wallpaper file from the system, loaded once. Null if there is none or it cannot be read.
    Image Wallpaper()
    {
        if (wallpaperTried) return wallpaper;
        wallpaperTried = true;
        try
        {
            var buffer = new StringBuilder(512);
            if (!SystemParametersInfo(SpiGetDeskWallpaper, (uint)buffer.Capacity, buffer, 0)) return null;
            string path = buffer.ToString();
            if (path.Length == 0 || !File.Exists(path)) return null;
            Image loaded = Image.LoadFromFile(path);
            if (loaded == null || loaded.IsEmpty()) return null;
            loaded.Convert(Image.Format.Rgba8);
            wallpaper = loaded;
        }
        catch (Exception)
        {
            wallpaper = null;
        }
        return wallpaper;
    }

    // Fill projection (cover, centred), as legacy Paw.cs PatchImage draws it. Cached per screen size.
    void EnsureCover(Image source, Vector2I screenSize)
    {
        if (coverBytes != null && coverFor == screenSize) return;
        int width = source.GetWidth();
        int height = source.GetHeight();
        float zoom = Math.Max(screenSize.X / (float)width, screenSize.Y / (float)height);
        int scaledWidth = Math.Max(screenSize.X, (int)Math.Round(width * zoom));
        int scaledHeight = Math.Max(screenSize.Y, (int)Math.Round(height * zoom));
        Image scaled = Image.CreateFromData(width, height, false, Image.Format.Rgba8, source.GetData());
        scaled.Resize(scaledWidth, scaledHeight, Image.Interpolation.Bilinear);
        coverBytes = scaled.GetData();
        coverWidth = scaledWidth;
        coverHeight = scaledHeight;
        coverOffsetX = (scaledWidth - screenSize.X) / 2;
        coverOffsetY = (scaledHeight - screenSize.Y) / 2;
        coverFor = screenSize;
    }

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellWindows
    {
        void TypeCount(); void TypeInfo(); void Ids(); void Invoke();
        void Count(); void Item(); void Enum(); void Register(); void Pending();
        void Revoke(); void Navigate(); void Activated();
        void FindWindowSW(ref object loc, ref object root, int cls, out int hwnd, int options,
            [MarshalAs(UnmanagedType.IDispatch)] out object result);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IService
    {
        void QueryService(ref Guid sid, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IBrowser browser);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBrowser
    {
        void GetWindow(); void Help(); void Insert(); void Menu(); void Remove(); void Status();
        void Modeless(); void Key(); void Browse(); void Stream(); void Control(); void Message();
        void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IView
    {
        void Mode(); void SetMode(); void Folder();
        void Item(int i, out IntPtr pidl);
        void Count(uint kind, out int count);
        void Items(); void Mark(); void Focused();
        void Position(IntPtr pidl, out Vector2I pt);
        void Spacing(out Vector2I pt); void DefaultSpacing(); void Auto(); void Select();
        void SelectAndPositionItems(uint count,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IntPtr[] pidls,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Vector2I[] coords, uint flags);
        void Group(); void GetGroup(); void SetProperty(); void Property(); void Tile(); void MoreTile(); void Text();
        void SetFlags(uint mask, uint flags);
        void GetFlags(out uint flags);
        void ColumnCount(); void Columns(); void GetColumns(); void GetItem(); void VisibleItem(); void Selected();
        void Selection(); void State(); void Verb(); void SetSize();
        void GetSize(out uint mode, out int size);
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageFactory
    {
        void GetImage(Vector2I requested, uint flags, out IntPtr bitmap);
    }

    [DllImport("ole32.dll")]
    static extern int CoInitializeEx(IntPtr reserved, uint coInit);

    [DllImport("shell32.dll", PreserveSig = false)]
    static extern void SHGetNameFromIDList(IntPtr pidl, uint format, [MarshalAs(UnmanagedType.LPWStr)] out string name);

    [DllImport("shell32.dll", PreserveSig = false)]
    static extern void SHCreateItemFromIDList(IntPtr pidl, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IImageFactory factory);

    [DllImport("user32.dll")]
    static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out Vector2I point);

    [DllImport("user32.dll")]
    static extern uint GetSysColor(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, StringBuilder data, uint winIni);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    const uint SrcCopy = 0x00CC0020;
    const uint CaptureBlt = 0x40000000;

    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint rop);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint first, uint lines, byte[] pixels, byte[] info, uint usage);
}
