using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace ClassIsland.AutomationKit.Infrastructure;

/// <summary>
/// 设置界面的构造辅助。全部用代码构建 Avalonia 控件，不引入 XAML，
/// 避免插件资源必须写绝对 pack URI 的问题。
/// </summary>
internal static class UiKit
{
    internal static StackPanel Panel() => new() { Spacing = 6 };

    internal static TextBlock Label(string text) => new()
    {
        Text = text,
        Margin = new Thickness(0, 6, 0, 0)
    };

    internal static TextBlock Hint(string text) => new()
    {
        Text = text,
        Opacity = 0.65,
        FontSize = 12,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap
    };

    internal static TextBox Box(string? text, string? watermark = null) => new()
    {
        Text = text ?? string.Empty,
        Watermark = watermark,
        MinWidth = 220
    };

    internal static TextBox Multiline(string? text, string? watermark = null, double height = 72) => new()
    {
        Text = text ?? string.Empty,
        Watermark = watermark,
        AcceptsReturn = true,
        Height = height
    };

    internal static CheckBox Check(string text, bool value) => new()
    {
        Content = text,
        IsChecked = value
    };

    internal static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = selected < 0 || selected >= items.Length ? 0 : selected,
        HorizontalAlignment = HorizontalAlignment.Left,
        MinWidth = 180
    };

    internal static int AsInt(string? text, int fallback, int min = int.MinValue, int max = int.MaxValue)
    {
        if (!int.TryParse(text?.Trim(), out var value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    internal static double AsDouble(string? text, double fallback)
    {
        return double.TryParse(text?.Trim(), out var value) ? value : fallback;
    }

    /// <summary>把多行文本按行拆成列表，去掉空行与首尾空白。</summary>
    internal static List<string> Lines(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
