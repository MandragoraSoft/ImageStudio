using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ImageStudio.Views;

// Widoczny, gdy pierwsza wartość to ten sam obiekt co druga (np. wiadomość i LastReply rozmowy); null nigdy nie pasuje
public sealed class SameReferenceToVisibilityConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [{ } a, { } b] && ReferenceEquals(a, b) ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
