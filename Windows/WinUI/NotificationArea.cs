using System.Runtime.InteropServices;

namespace BatteryViewer.WinUI;

internal sealed class NotificationArea : IDisposable
{
    private const uint Add = 0, Delete = 2, SetFocus = 3, SetVersion = 4;
    private const uint IconId = 1, CallbackMessage = 0x8051;
    private const int Select = 0x400, KeySelect = 0x401, ContextMenu = 0x7B;
    private const uint PopupFlags = 0x0002 | 0x0080 | 0x0100; // right button, no notification, return command
    private readonly nint window;
    private readonly WindowSubclass callback;
    private readonly Action open, speakBattery, speakPower, quit;
    private readonly uint explorerRestarted = RegisterWindowMessage("TaskbarCreated");
    private nint icon;
    private bool subclassed;

    internal bool IsVisible { get; private set; }

    internal NotificationArea(nint window, Action open, Action speakBattery, Action speakPower, Action quit)
    {
        this.window = window;
        this.open = open;
        this.speakBattery = speakBattery;
        this.speakPower = speakPower;
        this.quit = quit;
        callback = HandleWindowMessage;
        subclassed = SetWindowSubclass(window, callback, 66, 0);
    }

    internal bool SetVisible(bool visible)
    {
        if (visible == IsVisible) return true;
        if (!visible)
        {
            var data = Data();
            ShellNotifyIcon(Delete, ref data);
            IsVisible = false;
            return true;
        }

        if (!subclassed) return false;
        if (icon == 0)
            icon = LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"),
                1, 0, 0, 0x10 | 0x40);
        if (icon == 0) return false;

        var entry = Data();
        entry.Flags = 0x1 | 0x2 | 0x4 | 0x80; // callback, icon, tip, show standard tooltip
        entry.Icon = icon;
        if (!ShellNotifyIcon(Add, ref entry)) return false;
        entry.Version = 4;
        if (!ShellNotifyIcon(SetVersion, ref entry))
        {
            ShellNotifyIcon(Delete, ref entry);
            return false;
        }
        IsVisible = true;
        return true;
    }

    private IconData Data() => new()
    {
        Size = (uint)Marshal.SizeOf<IconData>(),
        Window = window,
        Id = IconId,
        Callback = CallbackMessage,
        Tip = "Battery % Viewer",
        Info = "",
        Title = ""
    };

    private nint HandleWindowMessage(nint hwnd, uint message, nuint wParam, nint lParam,
        nuint subclassId, nuint reference)
    {
        if (message == explorerRestarted && IsVisible)
        {
            IsVisible = false;
            SetVisible(true);
        }
        else if (message == CallbackMessage)
        {
            switch ((int)lParam & 0xFFFF)
            {
                case Select:
                case KeySelect:
                    open();
                    return 0;
                case ContextMenu:
                    ShowMenu(unchecked((short)wParam), unchecked((short)(wParam >> 16)));
                    return 0;
            }
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private void ShowMenu(int x, int y)
    {
        var menu = CreatePopupMenu();
        if (menu == 0) return;
        uint command;
        try
        {
            AppendMenu(menu, 0, 1, "&Open Battery % Viewer");
            AppendMenu(menu, 0, 2, "Speak &battery level");
            AppendMenu(menu, 0, 3, "Speak &power status");
            AppendMenu(menu, 0x800, 0, null);
            AppendMenu(menu, 0, 4, "&Quit Battery % Viewer");
            SetForegroundWindow(window);
            command = TrackPopupMenuEx(menu, PopupFlags, x, y, window, 0);
            PostMessage(window, 0, 0, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }

        switch (command)
        {
            case 1: open(); break;
            case 2: speakBattery(); break;
            case 3: speakPower(); break;
            case 4: quit(); break;
            default:
                var data = Data();
                ShellNotifyIcon(SetFocus, ref data);
                break;
        }
    }

    public void Dispose()
    {
        SetVisible(false);
        if (subclassed)
        {
            RemoveWindowSubclass(window, callback, 66);
            subclassed = false;
        }
        if (icon != 0)
        {
            DestroyIcon(icon);
            icon = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Callback;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    private delegate nint WindowSubclass(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref IconData data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, WindowSubclass callback, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, WindowSubclass callback, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)]
    private static extern nint LoadImage(nint instance, string path, uint type, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(nint menu, uint flags, nuint id, string? label);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(nint menu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint icon);
}
