using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SofaScript.State;

namespace SofaScript.Host;

/// <summary>Borderless fullscreen window hosting the chart display page.</summary>
public sealed class MainWindow : Window
{
    private const int WmSysCommand = 0x0112;
    private const int ScScreenSave = 0xF140;
    private const int ScMonitorPower = 0xF170;

    private readonly WebView2 _web;
    private readonly Uri _start;

    public MainWindow(Uri start)
    {
        _start = start;
        Title = "SofaScript";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Background = System.Windows.Media.Brushes.White;

        _web = new WebView2
        {
            CreationProperties = new CoreWebView2CreationProperties
            {
                UserDataFolder = System.IO.Path.Combine(AppPaths.DataDir, "WebView2"),

                // The Randomize beep plays without anyone touching the laptop.
                AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required",
            },
        };
        Content = _web;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += (_, _) => KeepAwake.Disable();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        KeepAwake.Enable();
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(BlockScreenSaver);
    }

    /// <summary>SetThreadExecutionState doesn't stop the screen saver; refusing these commands does.</summary>
    private static IntPtr BlockScreenSaver(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmSysCommand)
        {
            int command = (int)(wParam.ToInt64() & 0xFFF0);
            if (command is ScScreenSave or ScMonitorPower)
            {
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _web.EnsureCoreWebView2Async();
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            MessageBox.Show($"SofaScript needs the Microsoft Edge WebView2 runtime.\n\n{ex.Message}", "SofaScript");
            Close();
            return;
        }

        var settings = _web.CoreWebView2.Settings;
        settings.IsZoomControlEnabled = false; // Ctrl+wheel zoom would break the calibration.
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsStatusBarEnabled = false;
        _web.ZoomFactor = 1.0;

        _web.CoreWebView2.WebMessageReceived += (_, args) =>
        {
            if (args.TryGetWebMessageAsString() == "close")
            {
                Close();
            }
        };

        _web.CoreWebView2.Navigate(_start.ToString());
    }
}
