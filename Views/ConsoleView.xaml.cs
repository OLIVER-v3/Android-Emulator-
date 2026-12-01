using System.Collections.Specialized;
using System.Windows.Controls;
using Oliver.AndroidSimulator.Services;
using Oliver.AndroidSimulator.ViewModels;

namespace Oliver.AndroidSimulator.Views;

public partial class ConsoleView : UserControl
{
    public ConsoleView()
    {
        InitializeComponent();
        Loaded += (_, _) => { Hub.Log.Entries.CollectionChanged += OnChanged; ScrollToEnd(); };
        Unloaded += (_, _) => Hub.Log.Entries.CollectionChanged -= OnChanged;
    }

    private void OnChanged(object? s, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add) ScrollToEnd();
    }

    private void ScrollToEnd()
    {
        if (DataContext is ConsoleViewModel { AutoScroll: true } && Log.Items.Count > 0)
            Log.Dispatcher.BeginInvoke(() => { if (Log.Items.Count > 0) Log.ScrollIntoView(Log.Items[^1]); }, System.Windows.Threading.DispatcherPriority.Background);
    }
}
