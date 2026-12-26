using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using ClassIsland.Core.Abstractions.Controls;

namespace ClassIsland.AutomationKit.Rules;

/// <summary>
/// 「判断星期几」规则的设置界面。
/// </summary>
/// <remarks>
/// 界面一律用 C# 构建，不引入 XAML：
/// 插件程序集内的 XAML 资源需要绝对 pack URI（<c>pack://application:,,,/ClassIsland.AutomationKit;;;component/...</c>），
/// 否则会被解析到宿主程序集。用代码构建可以完全绕开这个坑，代价只是排版稍啰嗦。
/// </remarks>
public class DayOfWeekRuleSettingsControl : RuleSettingsControlBase<DayOfWeekRuleSettings>
{
    private static readonly (DayOfWeek Day, string Label)[] DayItems =
    [
        (DayOfWeek.Monday, "周一"),
        (DayOfWeek.Tuesday, "周二"),
        (DayOfWeek.Wednesday, "周三"),
        (DayOfWeek.Thursday, "周四"),
        (DayOfWeek.Friday, "周五"),
        (DayOfWeek.Saturday, "周六"),
        (DayOfWeek.Sunday, "周日")
    ];

    private readonly ComboBox _modeBox = new()
    {
        ItemsSource = new[] { "是其中之一", "不是其中之一" },
        HorizontalAlignment = HorizontalAlignment.Left,
        MinWidth = 160
    };

    private readonly Dictionary<DayOfWeek, CheckBox> _dayBoxes = [];
    private readonly TextBox _exceptBox = new()
    {
        AcceptsReturn = true,
        Height = 88,
        Watermark = "2026-12-26（每行一个，命中则本条规则判否）"
    };

    private bool _syncing;

    public DayOfWeekRuleSettingsControl()
    {
        Content = BuildUi();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings))
            {
                LoadFromSettings();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LoadFromSettings();
    }

    private Control BuildUi()
    {
        var panel = new StackPanel { Spacing = 6 };

        panel.Children.Add(new TextBlock { Text = "判定方式" });
        panel.Children.Add(_modeBox);

        panel.Children.Add(new TextBlock { Text = "星期", Margin = new Thickness(0, 6, 0, 0) });

        var dayPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (day, label) in DayItems)
        {
            var box = new CheckBox { Content = label, Margin = new Thickness(0, 0, 12, 0) };
            box.IsCheckedChanged += (_, _) => SyncDaysToSettings();
            _dayBoxes[day] = box;
            dayPanel.Children.Add(box);
        }

        panel.Children.Add(dayPanel);
        panel.Children.Add(new TextBlock { Text = "例外日期（调休、临时停课）", Margin = new Thickness(0, 6, 0, 0) });
        panel.Children.Add(_exceptBox);

        _modeBox.SelectionChanged += (_, _) =>
        {
            if (!_syncing && Settings != null && _modeBox.SelectedIndex >= 0)
            {
                Settings.Mode = (DayOfWeekMatchMode)_modeBox.SelectedIndex;
            }
        };

        _exceptBox.TextChanged += (_, _) =>
        {
            if (_syncing || Settings == null)
            {
                return;
            }

            Settings.ExceptDates = (_exceptBox.Text ?? string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        };

        return panel;
    }

    private void SyncDaysToSettings()
    {
        if (_syncing || Settings == null)
        {
            return;
        }

        Settings.Days = _dayBoxes
            .Where(pair => pair.Value.IsChecked == true)
            .Select(pair => pair.Key)
            .ToList();
    }

    private void LoadFromSettings()
    {
        if (Settings == null)
        {
            return;
        }

        _syncing = true;
        try
        {
            _modeBox.SelectedIndex = Settings.Mode == DayOfWeekMatchMode.Exclude ? 1 : 0;

            var selected = Settings.Days ?? [];
            foreach (var (day, box) in _dayBoxes)
            {
                box.IsChecked = selected.Contains(day);
            }

            _exceptBox.Text = string.Join(Environment.NewLine, Settings.ExceptDates ?? []);
        }
        finally
        {
            _syncing = false;
        }
    }
}
