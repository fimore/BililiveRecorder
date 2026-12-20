using System.Runtime.InteropServices;

namespace BililiveRecorder.WinUI.Services;

public sealed class TrayIconService : IDisposable
{
    private const int WindowProcIndex = -4;
    private const uint CallbackMessage = 0x8000 + 0x37;
    private const uint NotifyIconAdd = 0x00000000;
    private const uint NotifyIconModify = 0x00000001;
    private const uint NotifyIconDelete = 0x00000002;
    private const uint NotifyIconSetVersion = 0x00000004;
    private const uint NotifyIconVersion4 = 4;
    private const uint NotifyIconMessage = 0x00000001;
    private const uint NotifyIconIcon = 0x00000002;
    private const uint NotifyIconTip = 0x00000004;
    private const uint NotifyIconInfo = 0x00000010;
    private const uint ImageIcon = 1;
    private const uint LoadFromFile = 0x00000010;
    private const uint LoadDefaultSize = 0x00000040;
    private const uint MouseLeftButtonUp = 0x0202;
    private const uint MouseRightButtonUp = 0x0205;
    private const uint NotifyIconSelect = 0x0400;
    private const uint NotifyIconKeySelect = 0x0401;
    private const uint BalloonUserClick = 0x0405;
    private const uint ContextMenu = 0x007B;
    private const uint MenuString = 0x00000000;
    private const uint TrackReturnCommand = 0x0100;
    private const uint TrackRightButton = 0x0002;
    private const uint OpenCommand = 1001;
    private const uint ExitCommand = 1002;

    private readonly nint windowHandle;
    private readonly WindowProcedure windowProcedure;
    private readonly nint previousWindowProcedure;
    private readonly nint iconHandle;
    private NotifyIconData iconData;
    private bool disposed;

    public TrayIconService(nint windowHandle, string iconPath)
    {
        this.windowHandle = windowHandle;
        this.windowProcedure = WindowProc;
        this.previousWindowProcedure = SetWindowLongPtr(windowHandle, WindowProcIndex, Marshal.GetFunctionPointerForDelegate(this.windowProcedure));
        this.iconHandle = LoadImage(0, iconPath, ImageIcon, 0, 0, LoadFromFile | LoadDefaultSize);

        this.iconData = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            WindowHandle = windowHandle,
            Identifier = 1,
            Flags = NotifyIconMessage | NotifyIconIcon | NotifyIconTip,
            CallbackMessage = CallbackMessage,
            IconHandle = this.iconHandle,
            Tooltip = "BililiveRecorder",
        };

        _ = ShellNotifyIcon(NotifyIconAdd, ref this.iconData);
        this.iconData.VersionOrTimeout = NotifyIconVersion4;
        _ = ShellNotifyIcon(NotifyIconSetVersion, ref this.iconData);
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public bool ShowNotification(string title, string message)
    {
        if (this.disposed)
            return false;

        var data = this.iconData;
        data.Flags = NotifyIconInfo;
        data.InfoTitle = Truncate(title, 63);
        data.Info = Truncate(message, 255);
        return ShellNotifyIcon(NotifyIconModify, ref data);
    }

    // NOTIFYICONDATA reserves one UTF-16 unit in each buffer for the terminator.
    internal static string Truncate(string text, int limit) => text.Length <= limit
        ? text
        : text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];

    private nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        if (message == CallbackMessage)
        {
            var mouseMessage = unchecked((uint)(long)lParam) & 0xFFFF;
            if (mouseMessage is MouseLeftButtonUp or NotifyIconSelect or NotifyIconKeySelect or BalloonUserClick)
                OpenRequested?.Invoke(this, EventArgs.Empty);
            else if (mouseMessage is MouseRightButtonUp or ContextMenu)
                ShowContextMenu();
            return 0;
        }

        return CallWindowProc(this.previousWindowProcedure, hwnd, message, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == 0)
            return;

        try
        {
            _ = AppendMenu(menu, MenuString, OpenCommand, "打开 BililiveRecorder");
            _ = AppendMenu(menu, MenuString, ExitCommand, "退出");
            _ = GetCursorPos(out var cursor);
            _ = SetForegroundWindow(this.windowHandle);
            var command = TrackPopupMenu(menu, TrackReturnCommand | TrackRightButton, cursor.X, cursor.Y, 0, this.windowHandle, 0);
            if (command == OpenCommand)
                OpenRequested?.Invoke(this, EventArgs.Empty);
            else if (command == ExitCommand)
                ExitRequested?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _ = DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (this.disposed)
            return;
        this.disposed = true;

        _ = ShellNotifyIcon(NotifyIconDelete, ref this.iconData);
        if (this.previousWindowProcedure != 0)
            _ = SetWindowLongPtr(this.windowHandle, WindowProcIndex, this.previousWindowProcedure);
        if (this.iconHandle != 0)
            _ = DestroyIcon(this.iconHandle);
        GC.KeepAlive(this.windowProcedure);
    }

    private delegate nint WindowProcedure(nint hwnd, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public nint WindowHandle;
        public uint Identifier;
        public uint Flags;
        public uint CallbackMessage;
        public nint IconHandle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tooltip;

        public uint State;
        public uint StateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;

        public uint VersionOrTimeout;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;

        public uint InfoFlags;
        public Guid GuidItem;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadImageW")]
    private static extern nint LoadImage(nint instance, string name, uint type, int width, int height, uint loadFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint newValue);

    [DllImport("user32.dll")]
    private static extern nint CallWindowProc(nint previousProcedure, nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "AppendMenuW")]
    private static extern bool AppendMenu(nint menu, uint flags, uint identifier, string text);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rectangle);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);
}
