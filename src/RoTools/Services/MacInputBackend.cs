using System.Diagnostics;
using System.Runtime.InteropServices;
using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// macOS key/mouse injection through Quartz Event Services (CoreGraphics).
///
/// Events are posted to <c>kCGHIDEventTap</c>, i.e. at the very bottom of the
/// event stream, which is what makes them look like real hardware input to
/// Roblox. This requires the app to hold the Accessibility permission --
/// see <see cref="CheckPermissions"/>.
/// </summary>
public sealed class MacInputBackend : IInputBackend
{
    private const string CoreGraphics =
        "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation =
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ApplicationServices =
        "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";

    private const int SourceHidSystemState = 1;
    private const uint HidEventTap = 0;

    private const uint EventLeftMouseDown = 1;
    private const uint EventLeftMouseUp = 2;
    private const uint EventRightMouseDown = 3;
    private const uint EventRightMouseUp = 4;
    private const uint EventOtherMouseDown = 25;
    private const uint EventOtherMouseUp = 26;
    private const uint FieldMouseClickState = 1;

    public string Name => $"Quartz - {RuntimeInformation.OSArchitecture}";

    public bool IsFunctional => true;

    public void PressKey(KeyDefinition key, TimeSpan hold)
    {
        var source = CGEventSourceCreate(SourceHidSystemState);
        try
        {
            Post(CGEventCreateKeyboardEvent(source, key.MacKeyCode, true));
            var ms = (int)hold.TotalMilliseconds;
            if (ms > 0) Thread.Sleep(ms);
            Post(CGEventCreateKeyboardEvent(source, key.MacKeyCode, false));
        }
        finally
        {
            if (source != IntPtr.Zero) CFRelease(source);
        }
    }

    public void Click(ClickButton button)
    {
        var source = CGEventSourceCreate(SourceHidSystemState);
        try
        {
            var position = CurrentMouseLocation(source);
            var (downType, upType, index) = button switch
            {
                ClickButton.Right => (EventRightMouseDown, EventRightMouseUp, 1u),
                ClickButton.Middle => (EventOtherMouseDown, EventOtherMouseUp, 2u),
                _ => (EventLeftMouseDown, EventLeftMouseUp, 0u),
            };

            var down = CGEventCreateMouseEvent(source, downType, position, index);
            CGEventSetIntegerValueField(down, FieldMouseClickState, 1);
            Post(down);

            Thread.Sleep(8);

            var up = CGEventCreateMouseEvent(source, upType, position, index);
            CGEventSetIntegerValueField(up, FieldMouseClickState, 1);
            Post(up);
        }
        finally
        {
            if (source != IntPtr.Zero) CFRelease(source);
        }
    }

    public RobloxPresence DetectRoblox()
    {
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    var name = process.ProcessName;
                    if (!name.Contains("Roblox", StringComparison.OrdinalIgnoreCase)) continue;
                    if (name.Contains("Crash", StringComparison.OrdinalIgnoreCase)) continue;
                    return new RobloxPresence(true, $"Matched {name} (PID {process.Id}).");
                }
            }
        }
        catch (Exception)
        {
            // Enumeration can fail transiently; treat as "not found".
        }
        return RobloxPresence.None;
    }

    public bool FocusRoblox()
    {
        if (!DetectRoblox().Running) return false;
        try
        {
            // Cheaper and far more robust than reaching into AppKit from here.
            var psi = new ProcessStartInfo("/usr/bin/osascript")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-e");
            psi.ArgumentList.Add("tell application \"Roblox\" to activate");

            using var proc = Process.Start(psi);
            proc?.WaitForExit(1500);
        }
        catch (Exception)
        {
            return false;
        }

        Thread.Sleep(200);
        return true;
    }

    public PermissionState CheckPermissions()
    {
        try
        {
            return AXIsProcessTrusted()
                ? PermissionState.Ok
                : new PermissionState(false,
                    "Accessibility permission is required. Open System Settings -> " +
                    "Privacy & Security -> Accessibility and enable RoTools.");
        }
        catch (Exception)
        {
            return PermissionState.Ok;
        }
    }

    private static void Post(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        CGEventPost(HidEventTap, handle);
        CFRelease(handle);
    }

    private static CGPoint CurrentMouseLocation(IntPtr source)
    {
        var probe = CGEventCreate(source);
        if (probe == IntPtr.Zero) return default;
        var point = CGEventGetLocation(probe);
        CFRelease(probe);
        return point;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CGPoint
    {
        public double X;
        public double Y;
    }

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventSourceCreate(int stateId);

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventCreateKeyboardEvent(IntPtr source, ushort keyCode, bool keyDown);

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventCreateMouseEvent(IntPtr source, uint mouseType, CGPoint position, uint mouseButton);

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventCreate(IntPtr source);

    [DllImport(CoreGraphics)]
    private static extern CGPoint CGEventGetLocation(IntPtr handle);

    [DllImport(CoreGraphics)]
    private static extern void CGEventSetIntegerValueField(IntPtr handle, uint field, long value);

    [DllImport(CoreGraphics)]
    private static extern void CGEventPost(uint tap, IntPtr handle);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr handle);

    [DllImport(ApplicationServices)]
    private static extern bool AXIsProcessTrusted();
}
