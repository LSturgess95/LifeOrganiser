using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace LifeOrganiser.Services;

/// <summary>
/// A system-wide shortcut (e.g. Ctrl+Space) using the Win32 RegisterHotKey API.
/// Windows sends WM_HOTKEY to a hidden message-only window we create here.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x4C54; // "LT"

    [Flags]
    private enum Modifiers : uint
    {
        Alt = 0x1,
        Control = 0x2,
        Shift = 0x4,
        Win = 0x8,
        NoRepeat = 0x4000,
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly HwndSource _window;
    private bool _registered;

    public event EventHandler? Pressed;

    public GlobalHotkey()
    {
        // HWND_MESSAGE (-3) parent = an invisible window that only receives messages.
        var p = new HwndSourceParameters("LifeOrganiserHotkey") { ParentWindow = new IntPtr(-3), WindowStyle = 0 };
        _window = new HwndSource(p);
        _window.AddHook(WndProc);
    }

    /// <summary>Registers e.g. "Ctrl+Space". Returns false if the text is invalid or another app already owns that shortcut.</summary>
    public bool TryRegister(string gesture)
    {
        Unregister();
        if (!TryParse(gesture, out var mods, out var key)) return false;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        _registered = RegisterHotKey(_window.Handle, HotkeyId, (uint)(mods | Modifiers.NoRepeat), vk);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered) UnregisterHotKey(_window.Handle, HotkeyId);
        _registered = false;
    }

    /// <summary>"Ctrl+Shift+K" -> modifiers + key. Needs at least one modifier.</summary>
    public static bool IsValid(string gesture) => TryParse(gesture, out _, out _);

    private static bool TryParse(string gesture, out Modifiers mods, out Key key)
    {
        mods = 0;
        key = Key.None;
        var parts = (gesture ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;
        foreach (var part in parts[..^1])
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= Modifiers.Control; break;
                case "alt": mods |= Modifiers.Alt; break;
                case "shift": mods |= Modifiers.Shift; break;
                case "win": mods |= Modifiers.Win; break;
                default: return false;
            }
        }
        return Enum.TryParse(parts[^1], ignoreCase: true, out key) && key != Key.None;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }
}
