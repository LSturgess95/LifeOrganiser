using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LifeOrganiser;

/// <summary>true -> Visible, false -> Collapsed. Pass "invert" as the parameter to flip it.</summary>
public sealed class BoolToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        var b = value is true;
        if (parameter is "invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Collapses an element when a number is 0 (or the parameter "invert": shows it only when 0).</summary>
public sealed class CountToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        var any = value is int n && n > 0;
        if (parameter is "invert") any = !any;
        return any ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Collapses an element when a string is empty.</summary>
public sealed class TextToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        var has = value is string s && s.Length > 0;
        if (parameter is "invert") has = !has;
        return has ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// For radio buttons bound to a string: checked when the value equals the parameter;
/// checking it sets the value to the parameter.
/// </summary>
public sealed class EqualsToBool : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        => Equals(value?.ToString(), parameter?.ToString());

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => value is true && parameter is not null
            ? System.Convert.ChangeType(parameter, targetType, CultureInfo.InvariantCulture)
            : Binding.DoNothing;
}

/// <summary>Turns a 0-100 percentage into a width, given the full width as the parameter.</summary>
public sealed class PercentToWidth : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
    {
        var full = double.Parse(parameter?.ToString() ?? "100", CultureInfo.InvariantCulture);
        return value is double d ? full * Math.Clamp(d, 0, 100) / 100 : 0.0;
    }

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Turns a minutes number into a label: 60 -> "1 hour", others -> "15 min".</summary>
public sealed class MinutesLabel : IValueConverter
{
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        => value is 60 ? "1 hour" : $"{value} min";

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Places a dot on a timeline: values are [fraction 0-1, track width]. Returns the left edge,
/// centring a dot of the width given as the parameter (default 12).
/// </summary>
public sealed class FractionToLeft : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var size = double.Parse(parameter?.ToString() ?? "12", CultureInfo.InvariantCulture);
        if (values.Length < 2 || values[0] is not double f || values[1] is not double w) return 0.0;
        return Math.Max(0, Math.Min(w - size, f * w - size / 2));
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
