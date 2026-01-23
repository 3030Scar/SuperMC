using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel;
using WinRT;
using WinRT.Interop;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;
using Windows.Win32.Foundation;

namespace Emerald.Helpers;

public static class WindowManager
{
    #region Win32 API Imports for Icon and AUMID

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll", SetLastError = true)]
    private static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr ExtractIconEx(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClassLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

    private const uint WM_SETICON = 0x0080;
    private const int ICON_BIG = 1;
    private const int ICON_SMALL = 0;
    private const int GCL_HICON = -14;
    private const int GCL_HICONSM = -34;

    #endregion

    /// <summary>
    /// This will set the Window Icon for the given <see cref="global::Microsoft.UI.Xaml.Window" /> using the provided UnoIcon.
    /// </summary>
    public static void SetWindowIcon(this global::Microsoft.UI.Xaml.Window window, string iconpath = "icon.ico")
    {
#if WINDOWS
        try
        {
            var hWnd = global::WinRT.Interop.WindowNative.GetWindowHandle(window);
            var windowId = global::Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = global::Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            
            // Step 1: Set AUMID first (critical for taskbar icon)
            // Note: This is already set in App constructor, but we set it again here as a fallback
            try
            {
                SetCurrentProcessExplicitAppUserModelID("Riverside.Emerald.Launcher.2025");
                System.Diagnostics.Debug.WriteLine("✓ AUMID set successfully: Riverside.Emerald.Launcher.2025");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ Failed to set AUMID: {ex.Message}");
            }
            
            // Step 2: Extract icon from the EXE file itself (most reliable method)
            var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
            {
                try
                {
                    // Extract icons from the EXE file
                    if (ExtractIconEx(exePath, 0, out IntPtr hIconLarge, out IntPtr hIconSmall, 1) != IntPtr.Zero)
                    {
                        // Set both large and small icons using Win32 WM_SETICON
                        if (hIconLarge != IntPtr.Zero)
                        {
                            SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_BIG, hIconLarge);
                            // Also set the window class icon (affects taskbar)
                            SetClassLongPtr(hWnd, GCL_HICON, hIconLarge);
                            System.Diagnostics.Debug.WriteLine("✓ Win32 WM_SETICON (BIG) sent successfully from EXE");
                            System.Diagnostics.Debug.WriteLine("✓ Win32 SetClassLongPtr (GCL_HICON) set successfully");
                        }
                        
                        if (hIconSmall != IntPtr.Zero)
                        {
                            SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_SMALL, hIconSmall);
                            // Also set the window class small icon
                            SetClassLongPtr(hWnd, GCL_HICONSM, hIconSmall);
                            System.Diagnostics.Debug.WriteLine("✓ Win32 WM_SETICON (SMALL) sent successfully from EXE");
                            System.Diagnostics.Debug.WriteLine("✓ Win32 SetClassLongPtr (GCL_HICONSM) set successfully");
                        }
                        
                        // Also use AppWindow.SetIcon with the EXE path
                        appWindow.SetIcon(exePath);
                        System.Diagnostics.Debug.WriteLine($"✓ AppWindow.SetIcon set from EXE: {exePath}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("✗ ExtractIconEx failed to extract icons from EXE");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"✗ Failed to extract icons from EXE: {ex.Message}");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"✗ EXE path not found or invalid: {exePath}");
            }
            
            // Step 3: Fallback - Try to load icon from file if EXE extraction failed
            var possiblePaths = new[]
            {
                System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Icon.ico"),
                System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico"),
                System.IO.Path.Combine(AppContext.BaseDirectory, iconpath),
                System.IO.Path.GetFullPath(iconpath)
            };
            
            bool iconSet = false;
            string successPath = null;
            
            foreach (var path in possiblePaths)
            {
                try
                {
                    if (System.IO.File.Exists(path))
                    {
                        // Use absolute path for setting icon
                        var absolutePath = System.IO.Path.GetFullPath(path);
                        
                        // Use AppWindow.SetIcon (WinUI 3 method)
                        appWindow.SetIcon(absolutePath);
                        
                        // Also try to extract icons from the .ico file
                        if (ExtractIconEx(absolutePath, 0, out IntPtr hIconLarge, out IntPtr hIconSmall, 1) != IntPtr.Zero)
                        {
                            if (hIconLarge != IntPtr.Zero)
                            {
                                SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_BIG, hIconLarge);
                            }
                            if (hIconSmall != IntPtr.Zero)
                            {
                                SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_SMALL, hIconSmall);
                            }
                            System.Diagnostics.Debug.WriteLine("✓ Win32 WM_SETICON sent successfully from .ico file");
                        }
                        
                        successPath = absolutePath;
                        iconSet = true;
                        break;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"✗ Failed to set icon from path: {ex.Message}");
                }
            }
            
            if (iconSet)
            {
                System.Diagnostics.Debug.WriteLine($"✓ Window icon set successfully: {successPath}");
                System.Diagnostics.Debug.WriteLine($"   Icon file size: {new System.IO.FileInfo(successPath).Length} bytes");
            }
            
            // Set the Window Title
            if (appWindow.Title == "WinUI Desktop" || string.IsNullOrEmpty(appWindow.Title))
            {
                appWindow.Title = "Emerald Launcher";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"✗ Exception setting window icon: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"   Stack trace: {ex.StackTrace}");
        }
#else
        System.Diagnostics.Debug.WriteLine("✗ SetWindowIcon is not supported on this platform (not WINDOWS)");
#endif
    }
    /// <summary>
    /// Add mica and the icon to the <paramref name="window"/>
    /// </summary>
    public static MicaBackground? IntializeWindow(Window window)
    {
#if WINDOWS

        var s = new MicaBackground(window);
            s.TrySetMicaBackdrop();
            return s;
#endif
        return null;
    }

    /// <summary>
    /// Sets the customized titlebar if supported
    /// </summary>
    /// <exception cref="NullReferenceException"/>
    public static void SetTitleBar(Window window, UIElement AppTitleBar)
    {
        FrameworkElement RootUI = (FrameworkElement)window.Content;
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var titlebar = window.AppWindow.TitleBar;
            titlebar.ExtendsContentIntoTitleBar = true;

            void SetColor(ElementTheme acualTheme)
            {
                titlebar.ButtonBackgroundColor = titlebar.ButtonInactiveBackgroundColor = titlebar.ButtonPressedBackgroundColor = Colors.Transparent;
                switch (acualTheme)
                {
                    case ElementTheme.Dark:
                        titlebar.ButtonHoverBackgroundColor = Colors.Black;
                        titlebar.ButtonForegroundColor = Colors.White;
                        titlebar.ButtonHoverForegroundColor = Colors.White;
                        titlebar.ButtonPressedForegroundColor = Colors.Silver;
                        break;
                    case ElementTheme.Light:
                        titlebar.ButtonHoverBackgroundColor = Colors.White;
                        titlebar.ButtonForegroundColor = Colors.Black;
                        titlebar.ButtonHoverForegroundColor = Colors.Black;
                        titlebar.ButtonPressedForegroundColor = Colors.DarkGray;
                        break;
                }
            }

            RootUI.ActualThemeChanged += (s, _) => SetColor(s.ActualTheme);
            window.SetTitleBar(AppTitleBar);
            SetColor(RootUI.ActualTheme);
        }
        else
        {
            window.ExtendsContentIntoTitleBar = true;
            window.SetTitleBar(AppTitleBar);
        }
    }
}

public class WindowsSystemDispatcherQueueHelper
{
    private object? _dispatcherQueueController;

    [StructLayout(LayoutKind.Sequential)]
    internal struct DispatcherQueueOptions
    {
        internal int dwSize;
        internal int threadType;
        internal int apartmentType;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController([In] DispatcherQueueOptions options, [In, Out, MarshalAs(UnmanagedType.IUnknown)] ref object? dispatcherQueueController);

    public void EnsureWindowsSystemDispatcherQueueController()
    {
        if (Windows.System.DispatcherQueue.GetForCurrentThread() != null)
        {
            // one already exists, so we'll just use it.
            return;
        }

        if (_dispatcherQueueController == null)
        {
            DispatcherQueueOptions options;
            options.dwSize = Marshal.SizeOf(typeof(DispatcherQueueOptions));
            options.threadType = 2;
            options.apartmentType = 2;

            CreateDispatcherQueueController(options, ref _dispatcherQueueController);
        }
    }
}

public class MicaBackground
{
#if WINDOWS
    private readonly Window _window;
    public readonly MicaController MicaController = new();
    private SystemBackdropConfiguration _backdropConfiguration = new();
    private readonly WindowsSystemDispatcherQueueHelper _dispatcherQueueHelper = new();

    public MicaBackground(Window window)
    {
        _window = window;
    }

    public bool TrySetMicaBackdrop()
    {
        if (MicaController.IsSupported())
        {
            _dispatcherQueueHelper.EnsureWindowsSystemDispatcherQueueController();
            _window.Activated += WindowOnActivated;
            _window.Closed += WindowOnClosed;
            ((FrameworkElement)_window.Content).ActualThemeChanged += MicaBackground_ActualThemeChanged;
            _backdropConfiguration.IsInputActive = true;

            _backdropConfiguration.Theme = _window.Content switch
            {
                FrameworkElement { ActualTheme: ElementTheme.Dark } => SystemBackdropTheme.Dark,
                FrameworkElement { ActualTheme: ElementTheme.Light } => SystemBackdropTheme.Light,
                FrameworkElement { ActualTheme: ElementTheme.Default } => SystemBackdropTheme.Default,
                _ => throw new InvalidOperationException("Unknown theme")
            };

            MicaController.AddSystemBackdropTarget(_window.As<ICompositionSupportsSystemBackdrop>());
            MicaController.SetSystemBackdropConfiguration(_backdropConfiguration);

            return true;
        }

        return false;
    }

    private void MicaBackground_ActualThemeChanged(FrameworkElement sender, object args)
    {
        if (_backdropConfiguration != null)
        {
            SetConfigurationSourceTheme();
        }
    }

    private void SetConfigurationSourceTheme()
    {
        switch (((FrameworkElement)_window.Content).ActualTheme)
        {
            case ElementTheme.Dark: _backdropConfiguration.Theme = SystemBackdropTheme.Dark; break;
            case ElementTheme.Light: _backdropConfiguration.Theme = SystemBackdropTheme.Light; break;
            case ElementTheme.Default: _backdropConfiguration.Theme = SystemBackdropTheme.Default; break;
        }
    }

    private void WindowOnClosed(object sender, WindowEventArgs args)
    {
        MicaController.Dispose();
        _window.Activated -= WindowOnActivated;
        _backdropConfiguration = null!;
    }

    private void WindowOnActivated(object sender, WindowActivatedEventArgs args)
    {
        _backdropConfiguration.IsInputActive = args.WindowActivationState is not WindowActivationState.Deactivated;
    }
#endif
}
