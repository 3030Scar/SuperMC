using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Emerald.UserControls;

public class TaskToastManager
{
    private readonly Panel _container;
    private readonly List<TaskToastItem> _activeToasts = new();
    private const double ToastSpacing = 8;
    private const double BottomMargin = 16;
    private const double RightMargin = 16;

    private class TaskToastItem
    {
        public TaskToast Toast { get; set; }
        public string TaskId { get; set; }
        public bool IsCompleted { get; set; }
    }

    public TaskToastManager(Panel container)
    {
        _container = container ?? throw new ArgumentNullException(nameof(container));
    }

    public void ShowToast(string taskId, string title, string message = null, InfoBarSeverity severity = InfoBarSeverity.Informational, bool showProgress = false, bool isIndeterminate = false)
    {
        // Check if toast for this task already exists
        var existingToast = _activeToasts.FirstOrDefault(t => t.TaskId == taskId);
        if (existingToast != null)
        {
            // Update existing toast
            existingToast.Toast.SetTask(title, message, severity, showProgress, isIndeterminate);
            return;
        }

        // Create new toast
        var toast = new TaskToast();
        toast.SetTask(title, message, severity, showProgress, isIndeterminate);

        var toastItem = new TaskToastItem
        {
            Toast = toast,
            TaskId = taskId,
            IsCompleted = false
        };

        toast.Dismissed += (s, e) => RemoveToast(toastItem);

        // Position toast initially at bottom-right (will be adjusted after layout)
        toast.HorizontalAlignment = HorizontalAlignment.Right;
        toast.VerticalAlignment = VerticalAlignment.Bottom;
        toast.Margin = new Thickness(0, 0, RightMargin, BottomMargin);

        // Add to container
        _container.Children.Add(toast);
        _activeToasts.Add(toastItem);

        // Reposition all toasts after this toast is loaded and measured
        toast.Loaded += (s, e) =>
        {
            // Small delay to ensure layout is complete
            _ = toast.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                RepositionAllToasts();
            });
        };

        // Also handle size changes
        toast.SizeChanged += (s, e) =>
        {
            if (e.NewSize.Height != e.PreviousSize.Height)
            {
                RepositionAllToasts();
            }
        };
    }

    public void UpdateToast(string taskId, double progress, string message = null)
    {
        var toastItem = _activeToasts.FirstOrDefault(t => t.TaskId == taskId);
        if (toastItem != null)
        {
            toastItem.Toast.UpdateProgress(progress, message);
        }
    }

    public void CompleteToast(string taskId, bool success, string message = null)
    {
        var toastItem = _activeToasts.FirstOrDefault(t => t.TaskId == taskId);
        if (toastItem != null)
        {
            toastItem.IsCompleted = true;
            toastItem.Toast.CompleteTask(success, message);
        }
    }

    private void RemoveToast(TaskToastItem toastItem)
    {
        if (_container.Children.Contains(toastItem.Toast))
        {
            _container.Children.Remove(toastItem.Toast);
        }

        _activeToasts.Remove(toastItem);

        // Reposition remaining toasts
        RepositionAllToasts();
    }

    private void PositionToast(FrameworkElement toast, int index)
    {
        // Calculate vertical position from bottom
        double bottomOffset = BottomMargin;
        
        // Add spacing for each toast below this one
        for (int i = 0; i < index; i++)
        {
            if (i < _activeToasts.Count)
            {
                var previousToast = _activeToasts[i].Toast;
                // Use ActualHeight if available, otherwise use a default height
                double height = previousToast.ActualHeight > 0 ? previousToast.ActualHeight : 80;
                bottomOffset += height + ToastSpacing;
            }
        }

        // Position from bottom-right
        toast.HorizontalAlignment = HorizontalAlignment.Right;
        toast.VerticalAlignment = VerticalAlignment.Bottom;
        toast.Margin = new Thickness(0, 0, RightMargin, bottomOffset);
    }

    private void RepositionAllToasts()
    {
        for (int i = 0; i < _activeToasts.Count; i++)
        {
            PositionToast(_activeToasts[i].Toast, i);
        }
    }

    public void ClearAllToasts()
    {
        foreach (var toastItem in _activeToasts.ToList())
        {
            toastItem.Toast.Dismiss();
        }
    }

    public void RemoveCompletedToasts()
    {
        foreach (var toastItem in _activeToasts.Where(t => t.IsCompleted).ToList())
        {
            toastItem.Toast.Dismiss();
        }
    }
}
