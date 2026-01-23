using CommunityToolkit.WinUI.Helpers;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using PInvoke;
using System;
using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using WinRT;
using WinRT.Interop;

namespace Emerald.WinUI.Helpers
{
    public static class WindowManager
    {
        /// <summary>
        /// Add mica and the icon to the <paramref name="window"/>
        /// </summary>
        public static MicaBackground IntializeWindow(Window window)
        {
            // Try multiple icon paths
            var iconPaths = new[]
            {
                $@"{Package.Current.InstalledLocation.Path}\Assets\Icon.ico",
                $@"{Package.Current.InstalledLocation.Path}\Assets\icon.ico",
                $@"{Package.Current.InstalledLocation.Path}\Assets\icon_new.png"
            };

            IntPtr icon = IntPtr.Zero;
            foreach (var iconPath in iconPaths)
            {
                if (System.IO.File.Exists(iconPath))
                {
                    icon = User32.LoadImage(
                        hInst: IntPtr.Zero,
                        name: iconPath.ToCharArray(),
                        type: User32.ImageType.IMAGE_ICON,
                        cx: 32,  // Request 32x32 icon
                        cy: 32,
                        fuLoad: User32.LoadImageFlags.LR_LOADFROMFILE | User32.LoadImageFlags.LR_SHARED
                    );

                    if (icon != IntPtr.Zero)
                    {
                        System.Diagnostics.Debug.WriteLine($"Successfully loaded icon from: {iconPath}");
                        break;
                    }
                }
            }

            if (icon != IntPtr.Zero)
            {
                var Handle = WindowNative.GetWindowHandle(window);
                // Set both small and large icons
                User32.SendMessage(Handle, User32.WindowMessage.WM_SETICON, (IntPtr)0, icon); // ICON_SMALL (16x16)
                User32.SendMessage(Handle, User32.WindowMessage.WM_SETICON, (IntPtr)1, icon); // ICON_BIG (32x32)
                
                System.Diagnostics.Debug.WriteLine("Window icon set successfully");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("Failed to load any icon file");
            }

            if (SystemInformation.Instance.OperatingSystemVersion.Build > 22000)
            {
                var s = new MicaBackground(window);
                s.TrySetMicaBackdrop();
                return s;
            }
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
                AppWindow AppWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(window)));
                var titlebar = AppWindow.TitleBar;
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
    }
}
