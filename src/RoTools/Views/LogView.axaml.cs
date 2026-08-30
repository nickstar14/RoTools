using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RoTools.ViewModels;

namespace RoTools.Views;

public partial class LogView : UserControl
{
    private INotifyCollectionChanged? _subscribed;

    public LogView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebind();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>Follow the tail of the log the way a terminal would.</summary>
    private void Rebind()
    {
        if (_subscribed is not null) _subscribed.CollectionChanged -= OnEntriesChanged;
        _subscribed = (DataContext as LogViewModel)?.Entries;
        if (_subscribed is not null) _subscribed.CollectionChanged += OnEntriesChanged;
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add) return;
        this.FindControl<ScrollViewer>("LogScroller")?.ScrollToEnd();
    }
}
