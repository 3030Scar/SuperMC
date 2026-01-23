using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Threading.Tasks;
using Windows.UI;

namespace Emerald.UserControls;

public sealed partial class TaskToast : UserControl
{
    private DispatcherTimer _autoDismissTimer;
    private bool _isCompleted = false;

    public event EventHandler Dismissed;

    public TaskToast()
    {
        this.InitializeComponent();
        this.Loaded += TaskToast_Loaded;
    }

    private void TaskToast_Loaded(object sender, RoutedEventArgs e)
    {
        // Play slide-in animation
        SlideInStoryboard.Begin();
    }

    public void SetTask(string title, string message = null, InfoBarSeverity severity = InfoBarSeverity.Informational, bool showProgress = false, bool isIndeterminate = false, double progress = 0)
    {
        TitleText.Text = title;

        // Set message
        if (!string.IsNullOrWhiteSpace(message))
        {
            MessageText.Text = message;
            MessageText.Visibility = Visibility.Visible;
        }
        else
        {
            MessageText.Visibility = Visibility.Collapsed;
        }

        // Set progress bar
        if (showProgress)
        {
            ProgressBar.Visibility = Visibility.Visible;
            ProgressBar.IsIndeterminate = isIndeterminate;
            ProgressBar.Value = progress;
        }
        else
        {
            ProgressBar.Visibility = Visibility.Collapsed;
            // If it's a simple notification (no progress), auto-dismiss after 5 seconds
            if (severity == InfoBarSeverity.Informational || severity == InfoBarSeverity.Warning)
            {
                StartAutoDismissTimer(5);
            }
        }

        // Set icon and color based on severity
        UpdateSeverity(severity);
    }

    public void UpdateProgress(double progress, string message = null)
    {
        if (ProgressBar.Visibility == Visibility.Visible)
        {
            ProgressBar.Value = progress;
            ProgressBar.IsIndeterminate = false;
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            MessageText.Text = message;
            MessageText.Visibility = Visibility.Visible;
        }
    }

    public void CompleteTask(bool success, string message = null)
    {
        _isCompleted = true;

        // Update severity based on success
        var severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        UpdateSeverity(severity);

        // Update message if provided
        if (!string.IsNullOrWhiteSpace(message))
        {
            MessageText.Text = message;
            MessageText.Visibility = Visibility.Visible;
        }

        // Hide or complete progress bar
        if (ProgressBar.Visibility == Visibility.Visible)
        {
            ProgressBar.IsIndeterminate = false;
            ProgressBar.Value = success ? 100 : ProgressBar.Value;
        }

        // Auto-dismiss after 3 seconds
        StartAutoDismissTimer();
    }

    private void UpdateSeverity(InfoBarSeverity severity)
    {
        switch (severity)
        {
            case InfoBarSeverity.Informational:
                StatusIcon.Glyph = "\uE946"; // Info icon
                StatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 0, 120, 212));
                break;
            case InfoBarSeverity.Success:
                StatusIcon.Glyph = "\uE73E"; // Checkmark icon
                StatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 16, 124, 16));
                break;
            case InfoBarSeverity.Warning:
                StatusIcon.Glyph = "\uE7BA"; // Warning icon
                StatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 185, 0));
                break;
            case InfoBarSeverity.Error:
                StatusIcon.Glyph = "\uE783"; // Error icon
                StatusIcon.Foreground = new SolidColorBrush(Color.FromArgb(255, 232, 17, 35));
                break;
        }
    }

    private void StartAutoDismissTimer(int seconds = 3)
    {
        // Stop existing timer if any
        _autoDismissTimer?.Stop();

        // Create and start new timer
        _autoDismissTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(seconds)
        };
        _autoDismissTimer.Tick += (s, e) =>
        {
            _autoDismissTimer.Stop();
            Dismiss();
        };
        _autoDismissTimer.Start();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        // Stop auto-dismiss timer if running
        _autoDismissTimer?.Stop();
        Dismiss();
    }

    public void Dismiss()
    {
        // Play slide-out animation
        SlideOutStoryboard.Begin();
    }

    private void SlideOutStoryboard_Completed(object sender, object e)
    {
        // Notify parent that this toast has been dismissed
        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    public void CancelAutoDismiss()
    {
        _autoDismissTimer?.Stop();
    }
}
