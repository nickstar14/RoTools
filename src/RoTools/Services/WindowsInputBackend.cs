using System.Diagnostics;
using System.Runtime.InteropServices;
using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// Windows key/mouse injection through <c>SendInput</c>.
///
/// Keys are sent as *scan codes* (KEYEVENTF_SCANCODE) rather than virtual keys.
/// Roblox reads input through DirectInput / Raw Input, which ignores synthesised
/// virtual-key events but honours scan codes -- the same reason v1 depended on
/// the pydirectinput package.
/// </summary>
public sealed class WindowsInputBackend : IInputBackend
{
    public string Name => $"SendInput - {RuntimeInformation.OSArchitecture}";

    public bool IsFunctional => true;

    private static readonly string[] RobloxProcesses =
    {
        "RobloxPlayerBeta", "RobloxPlayer", "RobloxStudioBeta", "Windows10Universal",
    };

    public void PressKey(KeyDefinition key, TimeSpan hold)
    {
        var mapped = MapVirtualKey(key.WindowsVk, MAPVK_VK_TO_VSC_EX);
        var extended = (mapped & 0xE000) == 0xE000;
        var scanCode = (ushort)(mapped & 0xFF);
        if (scanCode == 0) scanCode = (ushort)MapVirtualKey(key.WindowsVk, MAPVK_VK_TO_VSC);

        SendKey(scanCode, extended, down: true);
        Sleep(hold);
        SendKey(scanCode, extended, down: false);
    }

    public void Click(ClickButton button)
    {
        var (down, up) = button switch
        {
            ClickButton.Right => (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP),
            ClickButton.Middle => (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP),
            _ => (MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP),
        };
        SendMouse(down);
        Thread.Sleep(8);
        SendMouse(up);
    }

    public RobloxPresence DetectRoblox()
    {
        // A visible window is the strongest signal: it means there is something to
        // send keys to. A bare process is not enough - Roblox routinely leaves one
        // behind after a crash, and reporting that as "running" is a lie.
        if (FindRobloxWindow() != IntPtr.Zero)
            return new RobloxPresence(true, "Matched a visible window titled \"Roblox\".");

        foreach (var name in RobloxProcesses)
        {
            try
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    using (process)
                    {
                        if (process.MainWindowHandle != IntPtr.Zero)
                            return new RobloxPresence(true, $"Matched {name} (PID {process.Id}).");

                        return new RobloxPresence(false,
                            $"{name} (PID {process.Id}) is running with no window - " +
                            "probably a leftover process. End it in Task Manager if you are not in a game.");
                    }
                }
            }
            catch (Exception)
            {
                // Process enumeration can race with a closing game; ignore.
            }
        }

        return RobloxPresence.None;
    }

    public bool FocusRoblox()
    {
        var hwnd = FindRobloxWindow();
        if (hwnd == IntPtr.Zero) return false;

        try
        {
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);

            // SetForegroundWindow is refused unless the calling thread shares
            // input state with the target, so attach to it briefly first.
            var target = GetWindowThreadProcessId(hwnd, out _);
            var self = GetCurrentThreadId();
            var attached = target != self && AttachThreadInput(self, target, true);
            SetForegroundWindow(hwnd);
            if (attached) AttachThreadInput(self, target, false);
        }
        catch (Exception)
        {
            return false;
        }

        Thread.Sleep(120);
        return true;
    }

    public PermissionState CheckPermissions() => PermissionState.Ok;

    // -- window lookup ---------------------------------------------------
    private static IntPtr FindRobloxWindow()
    {
        var found = IntPtr.Zero;
        try
        {
            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                var length = GetWindowTextLength(hwnd);
                if (length == 0) return true;

                var buffer = new char[length + 1];
                GetWindowText(hwnd, buffer, buffer.Length);
                var title = new string(buffer, 0, length);
                if (title.Contains("Roblox", StringComparison.OrdinalIgnoreCase))
                {
                    found = hwnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception)
        {
            // Fall through with IntPtr.Zero.
        }
        return found;
    }

    private static void Sleep(TimeSpan hold)
    {
        var ms = (int)hold.TotalMilliseconds;
        if (ms > 0) Thread.Sleep(ms);
    }

    // -- SendInput plumbing ----------------------------------------------
    private static void SendKey(ushort scanCode, bool extended, bool down)
    {
        var flags = KEYEVENTF_SCANCODE | (down ? 0u : KEYEVENTF_KEYUP);
        if (extended) flags |= KEYEVENTF_EXTENDEDKEY;

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT { wVk = 0, wScan = scanCode, dwFlags = flags },
            },
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    private static void SendMouse(uint flags)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            U = new InputUnion { mi = new MOUSEINPUT { dwFlags = flags } },
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_SCANCODE = 0x0008;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MAPVK_VK_TO_VSC = 0;
    private const uint MAPVK_VK_TO_VSC_EX = 4;
    private const int SW_RESTORE = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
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

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
