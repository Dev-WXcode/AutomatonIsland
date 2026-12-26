using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;

namespace ClassIsland.AutomationKit.Rules;

/// <summary>「日期区间内」规则的设置。</summary>
public class DateRangeRuleSettings
{
    /// <summary>起始日期，格式 yyyy-MM-dd；留空表示不限。</summary>
    public string StartDate { get; set; } = string.Empty;

    /// <summary>结束日期，格式 yyyy-MM-dd；留空表示不限。</summary>
    public string EndDate { get; set; } = string.Empty;
}

/// <summary>判断今天是否落在指定日期区间内（含边界）。</summary>
public static class DateRangeRuleHandler
{
    internal static bool Handle(object? settings)
    {
        if (settings is not DateRangeRuleSettings cfg)
        {
            return false;
        }

        var now = IAppHost.TryGetService<IExactTimeService>()?.GetCurrentLocalDateTime() ?? DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        if (DateOnly.TryParse(cfg.StartDate, out var start) && today < start)
        {
            return false;
        }

        if (DateOnly.TryParse(cfg.EndDate, out var end) && today > end)
        {
            return false;
        }

        Diag.Log($"日期区间判断：{today} 在 [{cfg.StartDate},{cfg.EndDate}] => true");
        return true;
    }
}

/// <summary>「日期区间内」设置界面。</summary>
public class DateRangeRuleSettingsControl : RuleSettingsControlBase<DateRangeRuleSettings>
{
    private readonly TextBox _start = UiKit.Box(null, "2026-12-20，留空不限");
    private readonly TextBox _end = UiKit.Box(null, "2027-01-10，留空不限");

    public DateRangeRuleSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("起始日期（yyyy-MM-dd）"));
        panel.Children.Add(_start);
        panel.Children.Add(UiKit.Label("结束日期（yyyy-MM-dd）"));
        panel.Children.Add(_end);
        panel.Children.Add(UiKit.Hint("用于考试周、假期等整段日期。区间两端都包含。")); 
        Content = panel;

        _start.TextChanged += (_, _) => Push();
        _end.TextChanged += (_, _) => Push();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings))
            {
                Pull();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Pull();
    }

    private void Pull()
    {
        if (Settings == null)
        {
            return;
        }

        _start.Text = Settings.StartDate;
        _end.Text = Settings.EndDate;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.StartDate = _start.Text ?? string.Empty;
        Settings.EndDate = _end.Text ?? string.Empty;
    }
}
