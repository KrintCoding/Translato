using System.Runtime.InteropServices;
using Translato.Core;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class InputHook : IDisposable
{
    private const uint WM_APP_APPLY = WM_APP + 1;
    private static readonly HashSet<uint> ModifierVks = [0x10, 0x11, 0x12, 0x14, 0x5B, 0x5C, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5];

    private readonly HookProc _mouseProc;
    private readonly HookProc _keyProc;
    private readonly ManualResetEventSlim _ready = new(), _applied = new();
    private volatile HotkeyBinding[] _bindings = [new()];
    private volatile bool _listening;
    private volatile bool _anyKey;
    private bool _swallowUp;
    private IntPtr _mouseHook, _keyHook;
    private readonly List<int> _registered = new();
    private uint _threadId;

    public event Action<int>? Triggered;
    public event Action<HotkeyBinding?>? Captured;
    public event Action<int, HotkeyBinding>? BindFailed;

    public InputHook()
    {
        _mouseProc = MouseProc;
        _keyProc = KeyProc;
    }

    public void Start(params HotkeyBinding[] bindings)
    {
        _bindings = bindings;
        new Thread(Run) { IsBackground = true, Name = "Translato input" }.Start();
        _ready.Wait(2000);
    }

    public void Set(HotkeyBinding[]? bindings = null, bool listening = false, bool anyKey = false, bool wait = false)
    {
        if (bindings != null) _bindings = bindings;
        _anyKey = anyKey;
        _listening = listening;
        if (_threadId == 0) return;
        _applied.Reset();
        PostThreadMessageW(_threadId, WM_APP_APPLY, IntPtr.Zero, IntPtr.Zero);
        if (wait) _applied.Wait(200);
    }

    public void Dispose()
    {
        if (_threadId != 0) PostThreadMessageW(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        PeekMessageW(out _, IntPtr.Zero, 0, 0, 0);
        Apply();
        _ready.Set();
        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message == WM_HOTKEY) Raise((int)msg.wParam - 1);
            else if (msg.message == WM_APP_APPLY)
            {
                Apply();
                _applied.Set();
            }
        }
        ReleaseAll();
    }

    private void ReleaseAll()
    {
        foreach (var id in _registered) UnregisterHotKey(IntPtr.Zero, id);
        _registered.Clear();
        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
        if (_keyHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyHook);
            _keyHook = IntPtr.Zero;
        }
    }

    private void Apply()
    {
        ReleaseAll();
        var bindings = _bindings;
        for (int i = 0; i < bindings.Length && !_listening; i++)
        {
            var b = bindings[i];
            if (b.Kind != "key") continue;
            if (RegisterHotKey(IntPtr.Zero, i + 1, b.Mods | MOD_NOREPEAT, b.Vk)) _registered.Add(i + 1);
            else
            {
                var failed = b;
                int index = i;
                ThreadPool.QueueUserWorkItem(_ => BindFailed?.Invoke(index, failed));
            }
        }
        var module = GetModuleHandleW(null);
        if (bindings.Any(b => b.Kind == "mouse") || _listening || _swallowUp)
            _mouseHook = SetWindowsHookExW(WH_MOUSE_LL, _mouseProc, module, 0);
        if (_listening)
            _keyHook = SetWindowsHookExW(WH_KEYBOARD_LL, _keyProc, module, 0);
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode == 0)
        {
            uint msg = (uint)wParam;
            bool down = msg is WM_MBUTTONDOWN or WM_XBUTTONDOWN;
            bool up = msg is WM_MBUTTONUP or WM_XBUTTONUP;
            if (down || up)
            {
                string button = "middle";
                if (msg is WM_XBUTTONDOWN or WM_XBUTTONUP)
                {
                    var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    button = (info.mouseData >> 16) == 1 ? "x1" : "x2";
                }
                if (up && _swallowUp)
                {
                    _swallowUp = false;
                    return new IntPtr(1);
                }
                if (_listening)
                {
                    if (down)
                    {
                        _listening = false;
                        _swallowUp = true;
                        var captured = HotkeyBinding.Mouse(button);
                        ThreadPool.QueueUserWorkItem(_ => Captured?.Invoke(captured));
                    }
                    return new IntPtr(1);
                }
                var bindings = _bindings;
                for (int i = 0; i < bindings.Length; i++)
                {
                    if (bindings[i].Kind != "mouse" || bindings[i].Button != button) continue;
                    if (down)
                    {
                        _swallowUp = true;
                        Raise(i);
                    }
                    return new IntPtr(1);
                }
            }
        }
        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    private IntPtr KeyProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode == 0 && _listening)
        {
            uint msg = (uint)wParam;
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                if (info.vkCode == 0x1B)
                {
                    _listening = false;
                    ThreadPool.QueueUserWorkItem(_ => Captured?.Invoke(null));
                    return new IntPtr(1);
                }
                if (!ModifierVks.Contains(info.vkCode))
                {
                    uint mods = (IsKeyDown(0x11) ? MOD_CONTROL : 0) | (IsKeyDown(0x12) ? MOD_ALT : 0) |
                                (IsKeyDown(0x10) ? MOD_SHIFT : 0) | (IsKeyDown(0x5B) || IsKeyDown(0x5C) ? MOD_WIN : 0);
                    if (mods == 0 && !_anyKey && !AllowedAlone(info.vkCode))
                        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
                    _listening = false;
                    var captured = HotkeyBinding.Key(info.vkCode, mods);
                    ThreadPool.QueueUserWorkItem(_ => Captured?.Invoke(captured));
                    return new IntPtr(1);
                }
            }
        }
        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    public static bool AllowedAlone(uint vk) =>
        vk is >= 0x70 and <= 0x87 or 0x13 or 0x91 or 0x2D or 0x2E or 0x24 or 0x23 or 0x21 or 0x22 or 0xC0
            or >= 0x60 and <= 0x6F;

    private void Raise(int action)
    {
        var handler = Triggered;
        if (handler != null) ThreadPool.QueueUserWorkItem(_ => handler(action));
    }

    private static readonly Dictionary<uint, string> SpecialKeys = new()
    {
        [0x20] = "Space", [0x09] = "Tab", [0x0D] = "Enter", [0x08] = "Backspace", [0x2D] = "Insert",
        [0x2E] = "Delete", [0x24] = "Home", [0x23] = "End", [0x21] = "PageUp", [0x22] = "PageDown",
        [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓", [0xC0] = "`", [0x13] = "Pause",
        [0x91] = "ScrollLock", [0x2C] = "PrintScreen",
    };

    public static string KeyName(uint vk)
    {
        if (vk is >= 0x70 and <= 0x87) return $"F{vk - 0x6F}";
        if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A) return ((char)vk).ToString();
        if (vk is >= 0x60 and <= 0x69) return $"Num{vk - 0x60}";
        if (SpecialKeys.TryGetValue(vk, out var name)) return name;
        var buf = new char[32];
        int n = GetKeyNameTextW((int)(MapVirtualKeyW(vk, 0) << 16), buf, buf.Length);
        return n > 0 ? new string(buf, 0, n) : $"VK{vk}";
    }

    public static string Describe(HotkeyBinding b, bool shortName = false)
    {
        if (b.Kind == "mouse")
        {
            return b.Button switch
            {
                "x1" => Core.Loc.T(shortName ? "key.mouse4" : "key.mouse4.long"),
                "x2" => Core.Loc.T(shortName ? "key.mouse5" : "key.mouse5.long"),
                _ => Core.Loc.T(shortName ? "key.wheel" : "key.wheel.long"),
            };
        }
        var parts = new List<string>();
        if ((b.Mods & MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((b.Mods & MOD_ALT) != 0) parts.Add("Alt");
        if ((b.Mods & MOD_SHIFT) != 0) parts.Add("Shift");
        if ((b.Mods & MOD_WIN) != 0) parts.Add("Win");
        parts.Add(KeyName(b.Vk));
        return string.Join(" + ", parts);
    }
}
