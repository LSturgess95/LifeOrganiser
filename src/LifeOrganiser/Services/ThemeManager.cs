using System.Windows;

namespace LifeOrganiser.Services;

/// <summary>
/// Swaps the colour dictionary (Themes/Dark.xaml or Themes/Light.xaml).
/// Because every control uses DynamicResource, open windows update straight away.
/// </summary>
public static class ThemeManager
{
    private static ResourceDictionary? _current;

    public static void Apply(AppTheme theme)
    {
        var file = theme == AppTheme.Dark ? "Dark.xaml" : "Light.xaml";
        var uri = new Uri($"pack://application:,,,/Themes/{file}", UriKind.Absolute);
        var next = new ResourceDictionary { Source = uri };
        var merged = Application.Current.Resources.MergedDictionaries;
        if (_current is not null) merged.Remove(_current);
        merged.Insert(0, next);
        _current = next;
    }
}
