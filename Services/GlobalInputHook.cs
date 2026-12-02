using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DeskPetHub.Models;

namespace DeskPetHub.Services;

public readonly record struct KeyActivityEvent(
    int VkCode,
    KeySide Side,
    int Row,
    int Col,
    bool IsHeavy,
    bool IsDown);

public readonly record struct MouseActivityEvent(
    double ScreenX,
    double ScreenY,
    double NormX,
    double NormY,
    bool LeftDown,
    bool RightDown,
    bool IsClickEvent,
    bool IsLeftButton,
    bool IsWheel);

public sealed class GlobalInputHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;

    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MOUSEWHEEL = 0x020A;

    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;
    private const int VK_P = 0x50;
    private const int VK_M = 0x4D;
    private const int VK_O = 0x4F;

    private delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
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
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private readonly LowLevelHookProc _keyboardProc;
    private readonly LowLevelHookProc _mouseProc;
    private IntPtr _keyboardHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    private readonly HashSet<int> _heldKeys = new();
    private bool _leftMouseDown;
    private bool _rightMouseDown;
    private double _lastNormX = 0.5;
    private double _lastNormY = 0.5;
    private bool _disposed;

    public event Action<KeyActivityEvent>? KeyActivity;
    public event Action<MouseActivityEvent>? MouseActivity;
    public event Action? ToggleClickThroughHotkey;
    public event Action? CycleSlotHotkey;
    public event Action? OpenOptionsHotkey;

    public GlobalInputHook()
    {
        _keyboardProc = KeyboardCallback;
        _mouseProc = MouseCallback;
    }

    public void Start()
    {
        if (_keyboardHookId != IntPtr.Zero) return;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        IntPtr hMod = GetModuleHandle(module?.ModuleName);

        _keyboardHookId = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
        _mouseHookId = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
    }

    private IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            bool isDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
            bool isUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

            if (isDown || isUp)
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)info.vkCode;

                if (isDown)
                {
                    bool firstPress = _heldKeys.Add(vk);
                    if (firstPress)
                    {
                        bool ctrl = IsKeyDown(VK_LCONTROL) || IsKeyDown(VK_RCONTROL);
                        bool alt = IsKeyDown(VK_LMENU) || IsKeyDown(VK_RMENU);

                        if (ctrl && alt && vk == VK_P)
                            ToggleClickThroughHotkey?.Invoke();
                        else if (ctrl && alt && vk == VK_M)
                            CycleSlotHotkey?.Invoke();
                        else if (ctrl && alt && vk == VK_O)
                            OpenOptionsHotkey?.Invoke();

                        var (side, row, col, isHeavy) = MapVirtualKey(vk);
                        KeyActivity?.Invoke(new KeyActivityEvent(vk, side, row, col, isHeavy, true));
                    }
                }
                else
                {
                    _heldKeys.Remove(vk);
                    var (side, row, col, isHeavy) = MapVirtualKey(vk);
                    KeyActivity?.Invoke(new KeyActivityEvent(vk, side, row, col, isHeavy, false));
                }
            }
        }

        return CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg == WM_MOUSEMOVE || msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP
                || msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP || msg == WM_MOUSEWHEEL)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                var bounds = SystemInformation.VirtualScreen;
                double nx = bounds.Width > 1 ? Math.Clamp((info.pt.x - bounds.Left) / (double)bounds.Width, 0.0, 1.0) : 0.5;
                double ny = bounds.Height > 1 ? Math.Clamp((info.pt.y - bounds.Top) / (double)bounds.Height, 0.0, 1.0) : 0.5;

                _lastNormX = nx;
                _lastNormY = ny;

                bool isClick = false;
                bool isLeftBtn = false;
                bool isWheel = false;

                switch (msg)
                {
                    case WM_LBUTTONDOWN:
                        _leftMouseDown = true;
                        isClick = true;
                        isLeftBtn = true;
                        break;
                    case WM_LBUTTONUP:
                        _leftMouseDown = false;
                        break;
                    case WM_RBUTTONDOWN:
                        _rightMouseDown = true;
                        isClick = true;
                        isLeftBtn = false;
                        break;
                    case WM_RBUTTONUP:
                        _rightMouseDown = false;
                        break;
                    case WM_MOUSEWHEEL:
                        isWheel = true;
                        break;
                }

                MouseActivity?.Invoke(new MouseActivityEvent(
                    info.pt.x, info.pt.y, _lastNormX, _lastNormY, _leftMouseDown, _rightMouseDown, isClick, isLeftBtn, isWheel));
            }
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static (KeySide Side, int Row, int Col, bool IsHeavy) MapVirtualKey(int vk)
    {
        if (vk == 0x20) return (KeySide.Both, 3, 4, true);
        if (vk == 0x0D) return (KeySide.Both, 2, 9, true);
        if (vk == 0x08) return (KeySide.Right, 0, 9, true);

        if (vk == 0x1B || vk == 0xC0) return (KeySide.Left, 0, 0, false);
        if (vk >= 0x31 && vk <= 0x35) return (KeySide.Left, 0, vk - 0x31, false);
        if (vk >= 0x36 && vk <= 0x39) return (KeySide.Right, 0, vk - 0x31, false);
        if (vk == 0x30) return (KeySide.Right, 0, 9, false);
        if (vk >= 0x70 && vk <= 0x75) return (KeySide.Left, 0, (vk - 0x70) % 5, false);
        if (vk >= 0x76 && vk <= 0x7B) return (KeySide.Right, 0, 5 + ((vk - 0x76) % 5), false);

        int[] row1 = { 0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4F, 0x50 };
        for (int i = 0; i < row1.Length; i++)
            if (vk == row1[i]) return (i < 5 ? KeySide.Left : KeySide.Right, 1, i, false);
        if (vk == 0x09) return (KeySide.Left, 1, 0, false);
        if (vk == 0xDB || vk == 0xDD || vk == 0xDC) return (KeySide.Right, 1, 9, false);

        int[] row2 = { 0x41, 0x53, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4B, 0x4C, 0xBA };
        for (int i = 0; i < row2.Length; i++)
            if (vk == row2[i]) return (i < 5 ? KeySide.Left : KeySide.Right, 2, i, false);
        if (vk == 0x14) return (KeySide.Left, 2, 0, false);
        if (vk == 0xDE) return (KeySide.Right, 2, 9, false);

        int[] row3 = { 0x5A, 0x58, 0x43, 0x56, 0x42, 0x4E, 0x4D, 0xBC, 0xBE, 0xBF };
        for (int i = 0; i < row3.Length; i++)
            if (vk == row3[i]) return (i < 5 ? KeySide.Left : KeySide.Right, 3, i, false);

        if (vk == 0xA0 || vk == 0xA2 || vk == 0xA4 || vk == 0x5B || vk == 0x10 || vk == 0x11 || vk == 0x12)
            return (KeySide.Left, 3, 0, false);

        if (vk == 0xA1 || vk == 0xA3 || vk == 0xA5 || vk == 0x5C
            || (vk >= 0x25 && vk <= 0x28) || (vk >= 0x60 && vk <= 0x6F))
            return (KeySide.Right, 3, 9, false);

        int col = Math.Abs(vk) % 10;
        int row = (Math.Abs(vk) / 10) % 3;
        return (col < 5 ? KeySide.Left : KeySide.Right, row, col, false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_keyboardHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }
        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }
}
