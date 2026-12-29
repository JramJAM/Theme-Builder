// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace JAMThemeBuilder;

internal sealed class WindowPlacement : IDisposable
{
    private readonly Window window;
    private readonly WindowBounds? saved;
    private readonly Size minimum;
    private HwndSource? source;
    private bool maximized, recoverOnRestore, queued, moving, displayChangedDuringMove;

    internal WindowPlacement(Window window, WindowBounds? saved)
    {
        this.window = window;
        this.saved = saved;
        minimum = new(window.MinWidth, window.MinHeight);
        window.SourceInitialized += Initialize;
        window.StateChanged += StateChanged;
    }

    public void Dispose()
    {
        window.SourceInitialized -= Initialize;
        window.StateChanged -= StateChanged;
        if (source is { IsDisposed: false }) source.RemoveHook(Message);
        source = null;
    }

    private void Initialize(object? sender, EventArgs args)
    {
        nint hwnd = new WindowInteropHelper(window).Handle;
        source = HwndSource.FromHwnd(hwnd);
        // A non-interactive capture window can explicitly opt out of placement.
        if (!window.ShowActivated && !window.ShowInTaskbar &&
            window.WindowStartupLocation == WindowStartupLocation.Manual && MonitorFromWindow(hwnd, 0) == 0) return;
        source?.AddHook(Message);
        if (saved == null)
        {
            // Respect an explicitly positioned new window. For centered windows, fit
            // the actual startup display chosen by WPF, which can be a secondary.
            if (window.WindowStartupLocation != WindowStartupLocation.Manual) Recover();
            return;
        }

        var displays = new List<Display>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (ReadDisplay(monitor) is { } display) displays.Add(display);
            return true;
        }, 0);
        if (SelectDisplay(displays, saved.Monitor) is not { } target) return;

        // Move the still-hidden HWND onto its destination before asking for its DPI.
        // The monitor origin is in physical pixels and must never be scaled.
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        if (MonitorFromWindow(hwnd, Nearest) != target.Handle) Move(hwnd, target.Work);
        Place(hwnd, target, saved);
        if (saved.Maximized) window.WindowState = WindowState.Maximized;
    }

    private void StateChanged(object? sender, EventArgs args)
    {
        if (window.WindowState != WindowState.Minimized)
            maximized = window.WindowState == WindowState.Maximized;
        if (recoverOnRestore && window.WindowState == WindowState.Normal) QueueRecovery();
    }

    internal WindowBounds Capture()
    {
        if (source is { IsDisposed: false } && ReadDisplay(MonitorFromWindow(source.Handle, Nearest)) is { } display)
        {
            if (window.WindowState == WindowState.Normal && GetWindowRect(source.Handle, out var rect))
                return Relative(display, rect.Bounds, Scale(source.Handle));

            // WPF translates WINDOWPLACEMENT workspace coordinates to screen DIPs,
            // accounting for a taskbar on the left or top of a monitor.
            Rect normal = window.RestoreBounds;
            if (!normal.IsEmpty)
            {
                var dpi = VisualTreeHelper.GetDpi(window);
                return new(normal.X - display.Work.X / dpi.DpiScaleX, normal.Y - display.Work.Y / dpi.DpiScaleY,
                    normal.Width, normal.Height, display.Id, maximized || window.WindowState == WindowState.Maximized);
            }
        }
        return saved ?? new(0, 0, window.Width, window.Height, "", maximized);
    }

    private nint Message(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        const int DisplayChange = 0x007E, SettingChange = 0x001A, SetWorkArea = 0x002F;
        const int DpiChanged = 0x02E0, EnterSizeMove = 0x0231, ExitSizeMove = 0x0232;
        if (msg == EnterSizeMove) moving = true;
        if (msg == ExitSizeMove)
        {
            moving = false;
            if (displayChangedDuringMove) QueueRecovery();
            displayChangedDuringMove = false;
        }
        if (msg == DisplayChange || (msg == SettingChange && wParam == SetWorkArea) ||
            msg == DpiChanged)
        {
            if (moving) displayChangedDuringMove = true;
            else QueueRecovery();
        }
        return 0;
    }

    private void QueueRecovery()
    {
        if (queued) return;
        queued = true;
        // Let Windows and WPF finish updating the display topology and DPI first.
        window.Dispatcher.InvokeAsync(() =>
        {
            queued = false;
            Recover();
        }, DispatcherPriority.Loaded);
    }

    private void Recover()
    {
        if (source is not { IsDisposed: false }) return;
        nint hwnd = source.Handle;
        recoverOnRestore = window.WindowState != WindowState.Normal;
        if (window.WindowState == WindowState.Minimized) return;
        if (ReadDisplay(MonitorFromWindow(hwnd, Nearest)) is not { } display) return;
        if (window.WindowState == WindowState.Maximized)
        {
            // Windows normally moves maximized windows itself. If it didn't,
            // reposition the normal window without leaving it unmaximized.
            if (MonitorFromWindow(hwnd, 0) != 0) return;
            var bounds = Capture();
            window.WindowState = WindowState.Normal;
            Place(hwnd, display, bounds);
            window.WindowState = WindowState.Maximized;
        }
        else if (GetWindowRect(hwnd, out var rect))
            Place(hwnd, display, Relative(display, rect.Bounds, Scale(hwnd)));
    }

    private void Place(nint hwnd, Display display, WindowBounds bounds)
    {
        double scale = Scale(hwnd);
        window.MinWidth = Math.Min(minimum.Width, display.Work.Width / scale);
        window.MinHeight = Math.Min(minimum.Height, display.Work.Height / scale);
        var adjusted = Fit(bounds, display.Work, scale, minimum);
        if (!GetWindowRect(hwnd, out var current) || current.Bounds != adjusted) Move(hwnd, adjusted);
    }

    internal sealed record Display(nint Handle, string Id, Int32Rect Work, bool Primary);

    internal static Display? SelectDisplay(List<Display> displays, string id) =>
        displays.Find(d => d.Id == id) ?? displays.Find(d => d.Primary) ?? displays.FirstOrDefault();

    internal static WindowBounds Relative(Display display, Int32Rect rect, double scale) =>
        new((rect.X - display.Work.X) / scale, (rect.Y - display.Work.Y) / scale,
            rect.Width / scale, rect.Height / scale, display.Id, false);

    internal static Int32Rect Fit(WindowBounds bounds, Int32Rect work, double scale, Size minimum)
    {
        int Pixels(double dip, double min, int max) => (int)Math.Clamp(
            double.IsFinite(dip) ? Math.Round(dip * scale) : 0, Math.Min(Math.Ceiling(min * scale), max), max);
        int width = Pixels(bounds.Width, Math.Max(1, minimum.Width), work.Width);
        int height = Pixels(bounds.Height, Math.Max(1, minimum.Height), work.Height);
        return new(work.X + Pixels(bounds.X, 0, work.Width - width),
            work.Y + Pixels(bounds.Y, 0, work.Height - height), width, height);
    }

    private static double Scale(nint hwnd) => GetDpiForWindow(hwnd) is > 0 and var dpi ? dpi / 96d : 1;

    private static void Move(nint hwnd, Int32Rect rect)
    {
        const uint NoZOrder = 0x0004, NoActivate = 0x0010;
        SetWindowPos(hwnd, 0, rect.X, rect.Y, rect.Width, rect.Height, NoZOrder | NoActivate);
    }

    private static Display? ReadDisplay(nint monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info) || info.Work.Right <= info.Work.Left || info.Work.Bottom <= info.Work.Top)
            return null;
        // DISPLAY numbers can change on reconnect. Prefer the monitor interface
        // name and store only a digest, keeping device paths out of settings.
        const uint DeviceInterfaceName = 1, Active = 1;
        string identity = info.Name;
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        for (uint i = 0; EnumDisplayDevices(info.Name, i, ref device, DeviceInterfaceName); i++)
        {
            if ((device.Flags & Active) == 0 || string.IsNullOrEmpty(device.Id)) continue;
            identity = device.Id;
            break;
        }
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.ToUpperInvariant())));
        return new(monitor, id, info.Work.Bounds, (info.Flags & 1) != 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public readonly Int32Rect Bounds => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    private const uint Nearest = 2;
    private delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string adapter, uint index, ref DisplayDevice device, uint flags);
}
