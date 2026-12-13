using System.Windows;
using System.Windows.Threading;

namespace LifeOrganiser;

/// <summary>
/// Scrolls an element into view once it has been drawn, when the bound value is true.
/// Used to show the row you picked with "Go to" on the search page.
/// </summary>
public static class Behaviours
{
    public static readonly DependencyProperty BringIntoViewProperty = DependencyProperty.RegisterAttached(
        "BringIntoView", typeof(bool), typeof(Behaviours), new PropertyMetadata(false, OnBringIntoViewChanged));

    public static bool GetBringIntoView(DependencyObject d) => (bool)d.GetValue(BringIntoViewProperty);
    public static void SetBringIntoView(DependencyObject d, bool value) => d.SetValue(BringIntoViewProperty, value);

    private static void OnBringIntoViewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element || e.NewValue is not true) return;
        void Scroll() => element.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => element.BringIntoView());
        if (element.IsLoaded) Scroll();
        else element.Loaded += (_, _) => Scroll();
    }
}
