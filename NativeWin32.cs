using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AntiAFK;

public record WindowEntry(IntPtr Hwnd, string Title)
{
    public string DisplayLabel => $"{Title}  [HWND: {Hwnd}]";
}

public static class NativeWin32
{
    private const int SW_MINIMIZE = 6;
    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;

    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_SCANCODE = 0x0008;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;

    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT_UNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUT_UNION U;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public static List<WindowEntry> ListVisibleWindows(string keyword = "")
    {
        var list = new List<WindowEntry>();
        string filter = keyword.Trim();

        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
                return true;

            int len = GetWindowTextLength(hwnd);
            if (len <= 0)
                return true;

            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            string title = sb.ToString().Trim();
            if (string.IsNullOrEmpty(title))
                return true;

            if (!string.IsNullOrEmpty(filter) &&
                !title.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            list.Add(new WindowEntry(hwnd, title));
            return true;
        }, IntPtr.Zero);

        return list;
    }

    public static (int Width, int Height)? GetClientSize(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
            return null;

        if (!GetClientRect(hwnd, out RECT rect))
            return null;

        int w = Math.Max(0, rect.Right - rect.Left);
        int h = Math.Max(0, rect.Bottom - rect.Top);
        return (w > 0 && h > 0) ? (w, h) : null;
    }

    public static (int Left, int Top, int Width, int Height)? GetClientScreenRect(IntPtr hwnd)
    {
        var size = GetClientSize(hwnd);
        if (size == null)
            return null;

        var pt = new POINT { X = 0, Y = 0 };
        if (!ClientToScreen(hwnd, ref pt))
            return null;

        return (pt.X, pt.Y, size.Value.Width, size.Value.Height);
    }

    public static bool MinimizeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
            return false;
        return ShowWindow(hwnd, SW_MINIMIZE);
    }

    public static bool FocusWindowReliably(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
            return false;

        if (IsIconic(hwnd))
            ShowWindow(hwnd, SW_RESTORE);

        IntPtr fgHwnd = GetForegroundWindow();
        if (fgHwnd == hwnd)
            return true;

        uint curTid = GetCurrentThreadId();
        uint fgTid = fgHwnd != IntPtr.Zero ? GetWindowThreadProcessId(fgHwnd, out _) : 0;
        uint targetTid = GetWindowThreadProcessId(hwnd, out _);

        bool attachedFg = false;
        bool attachedTarget = false;

        try
        {
            if (fgTid != 0 && fgTid != curTid)
                attachedFg = AttachThreadInput(curTid, fgTid, true);
            if (targetTid != 0 && targetTid != curTid)
                attachedTarget = AttachThreadInput(curTid, targetTid, true);

            BringWindowToTop(hwnd);
            ShowWindow(hwnd, SW_SHOW);
            SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attachedTarget)
                AttachThreadInput(curTid, targetTid, false);
            if (attachedFg)
                AttachThreadInput(curTid, fgTid, false);
        }

        return GetForegroundWindow() == hwnd;
    }

    private static ushort ResolveVirtualKey(string keyName) => keyName switch
    {
        "Space" => 0x20,
        "W" => 0x57,
        "A" => 0x41,
        "S" => 0x53,
        "D" => 0x44,
        _ => throw new ArgumentException($"Unsupported key: {keyName}")
    };

    private static void SendHardwareKey(ushort vkCode, int holdMs)
    {
        ushort scanCode = (ushort)MapVirtualKeyW(vkCode, 0);

        var down = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new INPUT_UNION
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = scanCode,
                    dwFlags = KEYEVENTF_SCANCODE
                }
            }
        };

        var up = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new INPUT_UNION
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = scanCode,
                    dwFlags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP
                }
            }
        };

        SendInput(1, new[] { down }, Marshal.SizeOf<INPUT>());
        if (holdMs > 0)
            Thread.Sleep(holdMs);
        SendInput(1, new[] { up }, Marshal.SizeOf<INPUT>());
    }

    private static void SendHardwareClickAtScreen(int screenX, int screenY, bool restoreCursor)
    {
        GetCursorPos(out POINT oldPos);
        try
        {
            SetCursorPos(screenX, screenY);
            Thread.Sleep(20);

            var down = new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUT_UNION { mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTDOWN } }
            };
            var up = new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUT_UNION { mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTUP } }
            };

            SendInput(1, new[] { down }, Marshal.SizeOf<INPUT>());
            Thread.Sleep(40);
            SendInput(1, new[] { up }, Marshal.SizeOf<INPUT>());
        }
        finally
        {
            if (restoreCursor)
            {
                Thread.Sleep(20);
                SetCursorPos(oldPos.X, oldPos.Y);
            }
        }
    }

    private static (int tx, int ty) CalcSafeClientPoint(IntPtr hwnd, double xRatio, double yRatio, bool isZh, int jitterPx = 8)
    {
        var size = GetClientSize(hwnd)
            ?? throw new InvalidOperationException(isZh
                ? "目標視窗客戶區太小或處於最小化狀態。"
                : "Target client area is minimized or too small.");

        int width = size.Width;
        int height = size.Height;
        if (width <= 20 || height <= 20)
            throw new InvalidOperationException(isZh ? "目標視窗尺寸過小。" : "Target window is too small.");

        int baseX = (int)(width * xRatio);
        int baseY = (int)(height * yRatio);
        int dx = jitterPx > 0 ? Random.Shared.Next(-jitterPx, jitterPx + 1) : 0;
        int dy = jitterPx > 0 ? Random.Shared.Next(-jitterPx, jitterPx + 1) : 0;

        int marginX = Math.Max(5, (int)(width * 0.02));
        int marginY = Math.Max(5, (int)(height * 0.02));

        int tx = Math.Clamp(baseX + dx, marginX, width - marginX);
        int ty = Math.Clamp(baseY + dy, marginY, height - marginY);
        return (tx, ty);
    }

    public static string ExecuteBriefForegroundAction(
        IntPtr hwnd,
        string actionMode,
        string keyName,
        double xRatio,
        double yRatio,
        int holdMs,
        bool minimizeAfter,
        bool isZh)
    {
        if (!IsWindow(hwnd))
            throw new InvalidOperationException(isZh ? "目標視窗已不存在。" : "Target window no longer exists.");

        IntPtr prevFg = GetForegroundWindow();
        bool wasAlreadyFg = prevFg == hwnd;

        if (!wasAlreadyFg)
        {
            if (!FocusWindowReliably(hwnd))
                throw new InvalidOperationException(isZh
                    ? "無法切換至目標視窗（若遊戲以管理員執行，請以管理員開啟本程式）。"
                    : "Unable to focus target window (run as Administrator if game is elevated).");
            Thread.Sleep(60);
        }

        string desc = string.Empty;
        try
        {
            if (actionMode == "key")
            {
                ushort vk = ResolveVirtualKey(keyName);
                SendHardwareKey(vk, holdMs);
                desc = isZh ? $"瞬切按鍵 [{keyName}]" : $"Pulse Key [{keyName}]";
            }
            else
            {
                var (tx, ty) = CalcSafeClientPoint(hwnd, xRatio, yRatio, isZh);
                var pt = new POINT { X = tx, Y = ty };
                ClientToScreen(hwnd, ref pt);
                SendHardwareClickAtScreen(pt.X, pt.Y, restoreCursor: true);
                desc = isZh ? $"瞬切點擊 ({tx}, {ty})" : $"Pulse Click ({tx}, {ty})";
            }
        }
        finally
        {
            Thread.Sleep(30);
            if (minimizeAfter)
            {
                MinimizeWindow(hwnd);
                desc += isZh ? "（已最小化）" : " (Minimized)";
            }
            if (!wasAlreadyFg && prevFg != IntPtr.Zero && IsWindow(prevFg))
            {
                FocusWindowReliably(prevFg);
            }
        }

        return desc;
    }

    public static string ExecuteForegroundClickOnly(IntPtr hwnd, double xRatio, double yRatio, bool isZh)
    {
        if (!IsWindow(hwnd))
            throw new InvalidOperationException(isZh ? "目標視窗已不存在。" : "Target window no longer exists.");

        if (GetForegroundWindow() != hwnd)
        {
            if (!FocusWindowReliably(hwnd))
                throw new InvalidOperationException(isZh
                    ? "無法將目標視窗切至前景。"
                    : "Unable to bring target window to foreground.");
            Thread.Sleep(60);
        }

        var (tx, ty) = CalcSafeClientPoint(hwnd, xRatio, yRatio, isZh);
        var pt = new POINT { X = tx, Y = ty };
        ClientToScreen(hwnd, ref pt);
        SendHardwareClickAtScreen(pt.X, pt.Y, restoreCursor: false);
        return isZh ? $"純點擊 ({tx}, {ty})" : $"Direct Click ({tx}, {ty})";
    }
}
