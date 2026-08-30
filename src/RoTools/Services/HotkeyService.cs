using System.Runtime.InteropServices;
using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// A single system-wide hotkey (the emergency stop). Both implementations run
/// their own message loop on a background thread, so nothing here touches the
/// UI thread.
/// </summary>
public interface IHotkeyService : IDisposable
{
    bool IsActive { get; }

    /// <summary>Non-null when the hotkey could not be registered.</summary>
    string? Unavailable { get; }

    event Action? Pressed;

    void Start(KeyDefinition key);

    void Stop();
}

public static class HotkeyService
{
    public static IHotkeyService Create()
    {
        if (OperatingSystem.IsWindows()) return new WindowsHotkeyService();
        if (OperatingSystem.IsMacOS()) return new MacHotkeyService();
        return new UnsupportedHotkeyService();
    }
}

internal sealed class UnsupportedHotkeyService : IHotkeyService
{
    public bool IsActive => false;

    public string? Unavailable => "Global hotkeys are not supported on this platform.";

#pragma warning disable CS0067 // never raised on unsupported platforms
    public event Action? Pressed;
#pragma warning restore CS0067

    public void Start(KeyDefinition key)
    {
    }

    public void Stop() { }

    public void Dispose() { }
}

/// <summary>
/// Windows implementation using <c>RegisterHotKey</c> with a null window, which
/// delivers WM_HOTKEY straight to the registering thread's message queue.
/// </summary>
internal sealed class WindowsHotkeyService : IHotkeyService
{
    private const int WM_HOTKEY = 0x0312;
    private const int WM_QUIT = 0x0012;
    private const int HotkeyId = 1;

    private Thread? _thread;
    private uint _threadId;
    private volatile bool _running;

    public bool IsActive => _running;

    public string? Unavailable { get; private set; }

    public event Action? Pressed;

    public void Start(KeyDefinition key)
    {
        Stop();
        Unavailable = null;

        var ready = new ManualResetEventSlim(false);
        _thread = new Thread(() => Pump(key, ready))
        {
            IsBackground = true,
            Name = "RoTools hotkey",
        };
        _thread.Start();
        ready.Wait(2000);
    }

    private void Pump(KeyDefinition key, ManualResetEventSlim ready)
    {
        _threadId = GetCurrentThreadId();
        try
        {
            if (!RegisterHotKey(IntPtr.Zero, HotkeyId, 0, key.WindowsVk))
            {
                Unavailable = $"{key.Display} is already claimed by another app.";
                ready.Set();
                return;
            }
        }
        catch (Exception ex)
        {
            Unavailable = ex.Message;
            ready.Set();
            return;
        }

        _running = true;
        ready.Set();

        try
        {
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_HOTKEY) Pressed?.Invoke();
            }
        }
        catch (Exception)
        {
            // Loop torn down; fall through to cleanup.
        }
        finally
        {
            _running = false;
            try { UnregisterHotKey(IntPtr.Zero, HotkeyId); } catch (Exception) { }
        }
    }

    public void Stop()
    {
        if (_thread is null) return;
        try
        {
            if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(1000);
        }
        catch (Exception)
        {
            // Best effort.
        }
        _thread = null;
        _threadId = 0;
        _running = false;
    }

    public void Dispose() => Stop();

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int x;
        public int y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}

/// <summary>
/// macOS implementation using a listen-only CGEventTap on a dedicated
/// CFRunLoop. Requires the Accessibility permission; without it the tap simply
/// never fires, so the failure is reported to the UI instead of being silent.
/// </summary>
internal sealed class MacHotkeyService : IHotkeyService
{
    private const string CoreGraphics =
        "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation =
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ApplicationServices =
        "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";

    private const uint SessionEventTap = 1;
    private const uint HeadInsertEventTap = 0;
    private const uint ListenOnly = 1;
    private const uint EventKeyDown = 10;
    private const uint FieldKeycode = 9;
    private const uint EncodingUtf8 = 0x08000100;

    private delegate IntPtr EventTapCallback(IntPtr proxy, uint type, IntPtr @event, IntPtr userInfo);

    private Thread? _thread;
    private EventTapCallback? _callback;      // kept alive for the native side
    private IntPtr _runLoop;
    private volatile bool _running;

    public bool IsActive => _running;

    public string? Unavailable { get; private set; }

    public event Action? Pressed;

    public void Start(KeyDefinition key)
    {
        Stop();
        Unavailable = null;

        if (!AXIsProcessTrusted())
        {
            Unavailable = "Grant Accessibility permission to enable the global hotkey.";
            return;
        }

        var ready = new ManualResetEventSlim(false);
        _thread = new Thread(() => Pump(key, ready))
        {
            IsBackground = true,
            Name = "RoTools hotkey",
        };
        _thread.Start();
        ready.Wait(2000);
    }

    private void Pump(KeyDefinition key, ManualResetEventSlim ready)
    {
        IntPtr tap = IntPtr.Zero, source = IntPtr.Zero, mode = IntPtr.Zero;
        try
        {
            _callback = (_, type, handle, _) =>
            {
                if (type == EventKeyDown &&
                    CGEventGetIntegerValueField(handle, FieldKeycode) == key.MacKeyCode)
                {
                    Pressed?.Invoke();
                }
                return handle;
            };

            tap = CGEventTapCreate(SessionEventTap, HeadInsertEventTap, ListenOnly,
                1UL << (int)EventKeyDown, _callback, IntPtr.Zero);
            if (tap == IntPtr.Zero)
            {
                Unavailable = "Could not create the event tap (Accessibility permission?).";
                ready.Set();
                return;
            }

            source = CFMachPortCreateRunLoopSource(IntPtr.Zero, tap, IntPtr.Zero);
            mode = CFStringCreateWithCString(IntPtr.Zero, "kCFRunLoopDefaultMode", EncodingUtf8);
            _runLoop = CFRunLoopGetCurrent();
            CFRunLoopAddSource(_runLoop, source, mode);
            CGEventTapEnable(tap, true);

            _running = true;
            ready.Set();
            CFRunLoopRun();
        }
        catch (Exception ex)
        {
            Unavailable = ex.Message;
            ready.Set();
        }
        finally
        {
            _running = false;
            try
            {
                if (tap != IntPtr.Zero) CGEventTapEnable(tap, false);
                if (source != IntPtr.Zero) CFRelease(source);
                if (mode != IntPtr.Zero) CFRelease(mode);
                if (tap != IntPtr.Zero) CFRelease(tap);
            }
            catch (Exception) { }
        }
    }

    public void Stop()
    {
        if (_thread is null) return;
        try
        {
            if (_runLoop != IntPtr.Zero) CFRunLoopStop(_runLoop);
            _thread.Join(1000);
        }
        catch (Exception)
        {
            // Best effort.
        }
        _thread = null;
        _runLoop = IntPtr.Zero;
        _callback = null;
        _running = false;
    }

    public void Dispose() => Stop();

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventTapCreate(uint tap, uint place, uint options,
        ulong eventsOfInterest, EventTapCallback callback, IntPtr userInfo);

    [DllImport(CoreGraphics)]
    private static extern void CGEventTapEnable(IntPtr tap, bool enable);

    [DllImport(CoreGraphics)]
    private static extern long CGEventGetIntegerValueField(IntPtr handle, uint field);

    [DllImport(CoreFoundation)]
    private static extern IntPtr CFMachPortCreateRunLoopSource(IntPtr allocator, IntPtr port, IntPtr order);

    [DllImport(CoreFoundation)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string value, uint encoding);

    [DllImport(CoreFoundation)]
    private static extern IntPtr CFRunLoopGetCurrent();

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopAddSource(IntPtr runLoop, IntPtr source, IntPtr mode);

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopRun();

    [DllImport(CoreFoundation)]
    private static extern void CFRunLoopStop(IntPtr runLoop);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr handle);

    [DllImport(ApplicationServices)]
    private static extern bool AXIsProcessTrusted();
}
