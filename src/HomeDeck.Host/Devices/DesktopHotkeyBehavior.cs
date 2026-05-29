using System.Runtime.InteropServices;
using HomeDeck.Core.Devices.Input;
using Microsoft.Maui.ApplicationModel;
using MauiApplication = Microsoft.Maui.Controls.Application;
using NativeWindow = Microsoft.UI.Xaml.Window;
using WinRT.Interop;

namespace HomeDeck.Host.Devices;

public sealed class DesktopHotkeyBehavior : IDesktopHotkeyBehavior
{
    private const int SW_RESTORE = 9;
    private volatile bool _shouldRestore;

    public void CaptureBeforeDesktopHotkey()
    {
        var hwnd = TryGetMainWindowHandle();
        if (hwnd == IntPtr.Zero)
        {
            _shouldRestore = false;
            return;
        }

        _shouldRestore = !IsIconic(hwnd);
    }

    public void RestoreAfterDesktopHotkey()
    {
        if (!_shouldRestore) return;

        _ = Task.Run(async () =>
        {
            // Let Win+D complete first.
            await Task.Delay(180).ConfigureAwait(false);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var hwnd = TryGetMainWindowHandle();
                if (hwnd == IntPtr.Zero) return;
                ShowWindow(hwnd, SW_RESTORE);
                SetForegroundWindow(hwnd);
            });
        });
    }

    private static IntPtr TryGetMainWindowHandle()
    {
        try
        {
            var mauiWindow = MauiApplication.Current?.Windows.FirstOrDefault();
            if (mauiWindow?.Handler?.PlatformView is NativeWindow native)
                return WindowNative.GetWindowHandle(native);
        }
        catch
        {
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);
}

