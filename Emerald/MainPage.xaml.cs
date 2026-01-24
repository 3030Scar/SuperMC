using System.Security.Cryptography.X509Certificates;
using CommonServiceLocator;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Installers;
using Emerald.Helpers;
using Emerald.Models;
using Emerald.Views;
using Emerald.Views.Settings;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;
using System.Threading.Tasks;
using System;

namespace Emerald;

public sealed partial class MainPage : Page
{
    private readonly Services.SettingsService SS;
    private UserControls.TaskToastManager _toastManager;

    public MainPage()
    {
        SS = Ioc.Default.GetService<Services.SettingsService>();
        this.InitializeComponent();
        this.Loaded += MainPage_Loaded;
        NavView.ItemInvoked += MainNavigationView_ItemInvoked;
    }
    private void MainNavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (!args.IsSettingsInvoked && NavView.SelectedItem is SquareNavigationViewItem itm)
        {
            itm.InvokePropertyChanged();
        }
    }

    void InitializeAppearance()
    {
        SS.Settings.App.Appearance.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName != null)
            {
                TintColor();
                this.GetThemeService().SetThemeAsync((AppTheme)SS.Settings.App.Appearance.Theme);
            }
        };
        void TintColor()
        {
            switch ((Helpers.Settings.Enums.MicaTintColor)SS.Settings.App.Appearance.MicaTintColor)
            {
                case Helpers.Settings.Enums.MicaTintColor.NoColor:
                    MainGrid.Background = null;
                    break;
                case Helpers.Settings.Enums.MicaTintColor.AccentColor:
                    MainGrid.Background = new SolidColorBrush((Color)Application.Current.Resources["SystemAccentColor"])
                    {
                        Opacity = (double)SS.Settings.App.Appearance.TintOpacity / 100
                    };
                    break;
                case Helpers.Settings.Enums.MicaTintColor.CustomColor:
                    var c = SS.Settings.App.Appearance.CustomMicaTintColor;
                    MainGrid.Background = new SolidColorBrush()
                    {
                        Color = c ?? Color.FromArgb(255, 234, 0, 94),
                        Opacity = (double)SS.Settings.App.Appearance.TintOpacity / 100
                    };
                    break;
            }
        }
        TintColor();
        this.GetThemeService().SetThemeAsync((AppTheme)SS.Settings.App.Appearance.Theme);

        //Mica (Windows 11)
        var mica = WindowManager.IntializeWindow(App.Current.MainWindow);
#if WINDOWS
        if (mica != null)
        {
            mica.MicaController.Kind = (MicaKind)SS.Settings.App.Appearance.MicaType;
            SS.Settings.App.Appearance.PropertyChanged += (s, e)
                => mica.MicaController.Kind = (MicaKind)SS.Settings.App.Appearance.MicaType;
        }
#endif
    }
    void InitializeNavView()
    {

        NavView.MenuItems.Add(new SquareNavigationViewItem("Home".Localize())
        {
            Thumbnail = "ms-appx:///Assets/NavigationViewIcons/home.png",
            FontIconGlyph = "\xE80F",
            Tag = "Home",
            SolidFontIconGlyph = "\xEA8A",
            IsSelected = true
        });

        NavView.MenuItems.Add(new SquareNavigationViewItem("Accounts".Localize())
        {
            Thumbnail = "ms-appx:///Assets/NavigationViewIcons/account.png",
            FontIconGlyph = "\xE77B",
            Tag = "Accounts",
            SolidFontIconGlyph = "\xE77B",
            IsSelected = false
        });

        NavView.FooterMenuItems.Add(new SquareNavigationViewItem("Tasks".Localize())
        {
            Thumbnail = "ms-appx:///Assets/NavigationViewIcons/tasks.png",
            Tag = "Tasks",
            FontIconGlyph = "\xE9D5",
            SolidFontIconGlyph = "\xE9D5",
            IsSelected = false
        });
        NavView.FooterMenuItems.Add(new SquareNavigationViewItem("Settings".Localize())
        {
            Thumbnail = "ms-appx:///Assets/NavigationViewIcons/settings.png",
            Tag = "Settings",
            FontIconGlyph = "\xE713",
            SolidFontIconGlyph = "\xE713",
            IsSelected = false
        });

        NavView.SelectedItem = NavView.MenuItems[0];

        NavView.Header = new NavViewHeader() { HeaderText = "Home".Localize(), HeaderMargin = GetNavViewHeaderMargin() };
        NavView.DisplayModeChanged += (_, _) => (NavView.Header as NavViewHeader).HeaderMargin = GetNavViewHeaderMargin();
        Navigate(NavView.SelectedItem as SquareNavigationViewItem);


    }
    private void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (OperatingSystem.IsWindows())
            Emerald.Helpers.WindowManager.SetTitleBar(App.Current.MainWindow, AppTitleBar);

        InitializeAppearance();
        InitializeNavView();
        InitializeToastNotifications();
        this.Loaded -= MainPage_Loaded;
    }

    private  Thickness GetNavViewHeaderMargin()
    {
        if (NavView.DisplayMode == NavigationViewDisplayMode.Minimal)
        {
            NavView.IsPaneToggleButtonVisible = true;
            return new Thickness(35, -40, 0, 0);
        }
        else
        {
            NavView.IsPaneToggleButtonVisible = false;
            return new Thickness(-30, -20, 0, 10);
        }
    }
    private void navView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        Navigate(NavView.SelectedItem as SquareNavigationViewItem);
    }

    private async void Navigate(SquareNavigationViewItem itm)
    {
        var serverStatusCard = this.FindName("ServerStatusCard") as UserControls.ServerStatusCard;
        
        switch (itm.Tag)
        {
            case "Tasks":
                frame.Content = new Page { Content = new UserControls.NotificationListControl() };
                (NavView.Header as NavViewHeader).HeaderText = "Tasks".Localize();
                await HideServerStatusCardAsync(serverStatusCard);
                break;
            case "Home":
                NavigateOnce(typeof(GamesPage));
                (NavView.Header as NavViewHeader).HeaderText = itm.Name;
                await ShowServerStatusCardAsync(serverStatusCard);
                break;
            case "Accounts":
                NavigateOnce(typeof(AccountsPage));
                (NavView.Header as NavViewHeader).HeaderText = itm.Name;
                await HideServerStatusCardAsync(serverStatusCard);
                break;
            case "Settings":
                NavigateOnce(typeof(SettingsPage));
                (NavView.Header as NavViewHeader).HeaderText = itm.Name;
                await HideServerStatusCardAsync(serverStatusCard);
                break;
            default:
                await HideServerStatusCardAsync(serverStatusCard);
                break;
        }
        (NavView.Header as NavViewHeader).HeaderMargin = GetNavViewHeaderMargin();
    }
    
    private async Task ShowServerStatusCardAsync(UserControls.ServerStatusCard card)
    {
        if (card == null) return;
        
        // If already visible, do nothing
        if (card.Visibility == Visibility.Visible && card.Opacity == 1.0)
            return;
        
        // Ensure RenderTransform is set
        if (card.RenderTransform == null || card.RenderTransform is not TranslateTransform)
        {
            card.RenderTransform = new TranslateTransform();
        }
        
        var transform = (TranslateTransform)card.RenderTransform;
        
        // Set initial state for animation
        card.Visibility = Visibility.Visible;
        card.Opacity = 0;
        transform.Y = -30;
        
        // Create storyboard for smooth entrance
        var storyboard = new Storyboard();
        
        // Fade in animation
        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(300)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(fadeIn, card);
        Storyboard.SetTargetProperty(fadeIn, "Opacity");
        storyboard.Children.Add(fadeIn);
        
        // Slide down animation
        var slideDown = new DoubleAnimation
        {
            From = -30,
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(350)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(slideDown, transform);
        Storyboard.SetTargetProperty(slideDown, "Y");
        storyboard.Children.Add(slideDown);
        
        storyboard.Begin();
        await Task.Delay(350); // Wait for animation to complete
    }
    
    private async Task HideServerStatusCardAsync(UserControls.ServerStatusCard card)
    {
        if (card == null) return;
        
        // If already hidden, do nothing
        if (card.Visibility == Visibility.Collapsed)
            return;
        
        // Ensure RenderTransform is set
        if (card.RenderTransform == null || card.RenderTransform is not TranslateTransform)
        {
            card.RenderTransform = new TranslateTransform();
        }
        
        var transform = (TranslateTransform)card.RenderTransform;
        
        // Create storyboard for smooth exit
        var storyboard = new Storyboard();
        
        // Fade out animation
        var fadeOut = new DoubleAnimation
        {
            From = card.Opacity,
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(250)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        Storyboard.SetTarget(fadeOut, card);
        Storyboard.SetTargetProperty(fadeOut, "Opacity");
        storyboard.Children.Add(fadeOut);
        
        // Slide up animation
        var slideUp = new DoubleAnimation
        {
            From = transform.Y,
            To = -30,
            Duration = new Duration(TimeSpan.FromMilliseconds(250)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        Storyboard.SetTarget(slideUp, transform);
        Storyboard.SetTargetProperty(slideUp, "Y");
        storyboard.Children.Add(slideUp);
        
        storyboard.Begin();
        await Task.Delay(250); // Wait for animation to complete
        
        // Hide the card after animation
        card.Visibility = Visibility.Collapsed;
    }

    private void NavigateOnce(Type type)
    {

        if (frame.Content == null || frame.Content.GetType() != type)
        {
            frame.Navigate(type, null, new EntranceNavigationTransitionInfo());
        }
    }

    private void InitializeToastNotifications()
    {
        // Initialize toast manager
        _toastManager = new UserControls.TaskToastManager(ToastContainer);

        // Get notification service
        var notificationService = Ioc.Default.GetService<CoreX.Notifications.INotificationService>();
        
        if (notificationService != null)
        {
            // Subscribe to collection changes
            notificationService.ActiveNotifications.CollectionChanged += (s, e) =>
            {
                if (e.NewItems != null)
                {
                    foreach (CoreX.Notifications.Notification notification in e.NewItems)
                    {
                        HandleNewNotification(notification);
                    }
                }
            };

            // Handle existing notifications
            foreach (var notification in notificationService.ActiveNotifications)
            {
                HandleNewNotification(notification);
            }
        }
    }

    private void HandleNewNotification(CoreX.Notifications.Notification notification)
    {
        // Map notification type to InfoBarSeverity
        var severity = notification.Type switch
        {
            CoreX.Notifications.NotificationType.Info => InfoBarSeverity.Informational,
            CoreX.Notifications.NotificationType.Success => InfoBarSeverity.Success,
            CoreX.Notifications.NotificationType.Warning => InfoBarSeverity.Warning,
            CoreX.Notifications.NotificationType.Error => InfoBarSeverity.Error,
            CoreX.Notifications.NotificationType.Progress => InfoBarSeverity.Informational,
            _ => InfoBarSeverity.Informational
        };

        // Show toast
        _toastManager.ShowToast(
            notification.Id,
            notification.Title,
            notification.Message,
            severity,
            showProgress: notification.Type == CoreX.Notifications.NotificationType.Progress,
            isIndeterminate: notification.IsIndeterminate
        );

        // Subscribe to property changes to update toast
        notification.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(notification.Progress) || e.PropertyName == nameof(notification.Message))
            {
                _toastManager.UpdateToast(notification.Id, notification.Progress * 100, notification.Message);
            }
            else if (e.PropertyName == nameof(notification.IsCompleted))
            {
                if (notification.IsCompleted)
                {
                    var success = notification.Type == CoreX.Notifications.NotificationType.Success;
                    _toastManager.CompleteToast(notification.Id, success, notification.Message);
                }
            }
            else if (e.PropertyName == nameof(notification.Type))
            {
                // Update severity if type changed
                var newSeverity = notification.Type switch
                {
                    CoreX.Notifications.NotificationType.Success => InfoBarSeverity.Success,
                    CoreX.Notifications.NotificationType.Error => InfoBarSeverity.Error,
                    CoreX.Notifications.NotificationType.Warning => InfoBarSeverity.Warning,
                    _ => InfoBarSeverity.Informational
                };
                
                _toastManager.ShowToast(
                    notification.Id,
                    notification.Title,
                    notification.Message,
                    newSeverity,
                    showProgress: notification.Type == CoreX.Notifications.NotificationType.Progress,
                    isIndeterminate: notification.IsIndeterminate
                );
            }
        };
    }
}
