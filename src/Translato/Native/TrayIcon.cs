using System.Runtime.InteropServices;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class TrayIcon : NativeWindow
{
    public const string ClassName = Translato.Core.Edition.Id + ".TrayHost";
    private const uint WM_TRAY = WM_APP + 10;
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETVERSION = 4;
    private const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;

    public static readonly uint ShowInstanceMessage = RegisterWindowMessageW("Translato.ShowMainWindow");
    private readonly uint _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private const uint NIN_BALLOONUSERCLICK = 0x405;
    private readonly IntPtr _icon;
    private Action? _balloonClicked;

    public event Action? OpenRequested;
    public event Action? MenuRequested;
    public event Action? DisplaysChanged;

    public TrayIcon(string iconPath)
    {
        Create(ClassName, WS_EX_TOOLWINDOW, WS_POPUP, new RECT(0, 0, 0, 0), "Translato");
        _icon = LoadImageW(IntPtr.Zero, iconPath, 1,
            GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), 0x10);
        Add();
    }

    private NOTIFYICONDATAW Data() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = Handle,
        uID = 1,
        uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
        uCallbackMessage = WM_TRAY,
        hIcon = _icon,
        szTip = "Translato",
        szInfo = "",
        szInfoTitle = "",
    };

    private void Add()
    {
        var d = Data();
        Shell_NotifyIconW(NIM_ADD, ref d);
        d.uVersion = 4;
        Shell_NotifyIconW(NIM_SETVERSION, ref d);
    }

    public void SetTooltip(string text)
    {
        var d = Data();
        d.szTip = text.Length > 127 ? text[..127] : text;
        Shell_NotifyIconW(NIM_MODIFY, ref d);
    }

    public void ShowBalloon(string title, string text, Action clicked)
    {
        _balloonClicked = clicked;
        var d = Data();
        d.uFlags |= 0x10;
        d.szInfoTitle = title;
        d.szInfo = text;
        d.dwInfoFlags = 0x4 | 0x20;
        d.hBalloonIcon = _icon;
        Shell_NotifyIconW(NIM_MODIFY, ref d);
    }

    protected override IntPtr WndProc(uint msg, IntPtr w, IntPtr l)
    {
        if (msg == WM_TRAY)
        {
            uint evt = (uint)(l.ToInt64() & 0xFFFF);
            if (evt == WM_LBUTTONUP)
            {
                OpenRequested?.Invoke();
            }
            else if (evt == WM_CONTEXTMENU)
            {
                MenuRequested?.Invoke();
            }
            else if (evt == NIN_BALLOONUSERCLICK)
            {
                _balloonClicked?.Invoke();
            }
            return IntPtr.Zero;
        }
        if (msg == _taskbarCreated)
        {
            Add();
            return IntPtr.Zero;
        }
        if (msg == ShowInstanceMessage)
        {
            OpenRequested?.Invoke();
            return IntPtr.Zero;
        }
        if (msg is WM_DISPLAYCHANGE or WM_DPICHANGED or WM_SETTINGCHANGE) DisplaysChanged?.Invoke();
        return base.WndProc(msg, w, l);
    }

    public override void Dispose()
    {
        var d = Data();
        Shell_NotifyIconW(NIM_DELETE, ref d);
        if (_icon != IntPtr.Zero) DestroyIcon(_icon);
        base.Dispose();
    }
}
